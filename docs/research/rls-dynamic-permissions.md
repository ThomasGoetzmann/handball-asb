# Recherche : RLS dynamique piloté par une table de permissions (Postgres/Supabase)

Date de la recherche : 2026-09-06
Contexte : éclaire le ticket GitHub #143 "Recherche : RLS dynamique piloté par une table de permissions (Postgres/Supabase)", enfant de la carte #142 "Itération v3 (multi-équipe, bénévoles, RBAC)". Ce ticket débloque le futur ticket #145 ("RBAC schema") qui tranchera le schéma final — ce document rapporte des faits et compromis sourcés, **sans proposer ni trancher de schéma**.

Point de départ du projet (pour cadrer la recherche, non détaillé ici) : le schéma actuel (`supabase/migrations/20260825000000_init_schema.sql`) utilise déjà des fonctions `SECURITY DEFINER` marquées `stable` (`public.is_admin()`, `public.has_active_membership(p_team_id, p_role)`) qui interrogent les tables `user`/`membership` à chaque appel de policy, plutôt qu'un claim JWT pré-calculé. La question posée par #142 est de savoir comment faire évoluer ce pattern vers un modèle rôle→permission→ressource configurable en base (tables `role`/`permission`/table de jointure), et ce que ça change en termes de perf et de fraîcheur des autorisations.

---

## 1. Patterns RLS reconnus pour un modèle rôle→permission→ressource configurable

### 1.1 Fonctions SECURITY DEFINER encapsulant la logique (déjà le pattern de ce repo)

- La documentation officielle Postgres sur `CREATE POLICY` précise que les expressions de policy s'exécutent avec les privilèges de l'utilisateur qui lance la requête, mais qu'une **fonction `SECURITY DEFINER`** peut être utilisée pour accéder à des données que l'appelant n'a pas le droit de lire directement. Source : [PostgreSQL docs — CREATE POLICY](https://www.postgresql.org/docs/current/sql-createpolicy.html).
- Le guide officiel Supabase sur les RLS explique que joindre directement une seconde table protégée par RLS depuis une policy peut créer une **récursion** (la policy de la table jointe se réévalue elle-même). La solution documentée est d'encapsuler la lecture de la table d'autorisation dans une fonction `SECURITY DEFINER` qui **bypass** les policies de cette table jointe, cassant ainsi la récursion — exactement le rôle que joue déjà `has_active_membership()` dans ce repo pour `membership`. Source : [Supabase Docs — Row Level Security](https://supabase.com/docs/guides/database/postgres/row-level-security).
- Conclusion transposable : passer à un modèle `role`/`permission`/`role_permission` **n'oblige pas** à abandonner ce pattern — une fonction `SECURITY DEFINER` (ex. `public.has_permission(p_team_id uuid, p_permission text)`) qui fait la jointure `membership → role → role_permission → permission` en interne resterait cohérente avec l'architecture actuelle et évite d'exposer ces tables à des policies RLS directes dans chaque table métier.

### 1.2 Marquage `STABLE` des fonctions utilisées en policy

- Postgres définit officiellement `STABLE` comme : *"A STABLE function cannot modify the database and is guaranteed to return the same results given the same arguments for all rows within a single statement."* Cette catégorie *"allows the optimizer to optimize multiple calls of the function to a single call"* et rend valide son usage dans une condition de scan indexé (contrairement à `VOLATILE`). Source : [PostgreSQL docs — Function Volatility Categories](https://www.postgresql.org/docs/current/xfunc-volatility.html).
- Le repo actuel marque déjà `is_admin()`, `has_active_membership()` et `rdv_team_id()` en `stable` — un éventuel `has_permission()` équivalent devrait suivre la même convention pour bénéficier de la même optimisation.

### 1.3 Le pattern `(select auth.uid())` / `(select ma_fonction())`

- La documentation officielle Supabase ("RLS Performance and Best Practices") documente explicitement le fait qu'envelopper un appel de fonction dans un `select` (ex. `(select auth.uid())` au lieu de `auth.uid()` nu, ou `(select public.has_permission(...))` au lieu d'un appel nu) déclenche un **`initPlan`** côté planificateur Postgres : le résultat est mis en cache **une fois par requête** au lieu d'être réévalué à chaque ligne candidate. Source : [Supabase Docs — RLS Performance and Best Practices](https://supabase.com/docs/guides/troubleshooting/rls-performance-and-best-practices-Z5Jjwv), recoupé avec la discussion GitHub d'origine [supabase/discussions#14576](https://github.com/orgs/supabase/discussions/14576).
- **Réserve méthodologique** : ce pattern ne fonctionne (et n'est valide) que si le résultat de la fonction ne dépend pas des colonnes de la ligne courante — ce qui est le cas pour des fonctions paramétrées uniquement par `auth.uid()` implicite et par des colonnes constantes au sein de la requête (ex. `p_team_id` fixé par le contexte de la policy), mais **pas** si la fonction doit varier ligne par ligne (ex. si `p_team_id` variait par ligne dans un futur schéma multi-équipe avec des jointures complexes — point à vérifier au moment d'écrire le schéma final).

### 1.4 Index sur les colonnes de jointure

- Le guide Supabase RLS souligne : *"add an index on every column your policies filter on. Postgres evaluates the policy against each candidate row, so an unindexed filter column turns a read into a sequential scan."* Il précise aussi que pour un index composite, **la colonne filtrée doit être en tête** (leading column) pour être exploitée par le planificateur. Source : [Supabase Docs — Row Level Security](https://supabase.com/docs/guides/database/postgres/row-level-security).
- Application directe au modèle configurable envisagé : une table de jointure `role_permission(role_id, permission_id)` devrait porter un index (composite ou couvrant) sur `(role_id, permission_id)` — et la table `membership`/équivalent devrait garder son index existant sur `(user_id, team_id)` ou similaire, la fonction `SECURITY DEFINER` faisant ensuite la jointure vers `role_permission`/`permission` en interne.
- **Point non trouvé dans une source officielle** : aucune page Supabase/Postgres officielle ne documente spécifiquement un "index partiel" pour ce cas de jointure à 2-3 tables (role/permission/role_permission) — c'est une déduction générale des principes d'indexation ci-dessus, pas une recommandation nommément documentée pour ce schéma précis.

---

## 2. Impact sur les performances

### 2.1 Chiffres publiés par Supabase (benchmarks internes)

La documentation officielle "RLS Performance and Best Practices" (convertie depuis la discussion GitHub [supabase/discussions#14576](https://github.com/orgs/supabase/discussions/14576), postée par l'équipe Supabase) publie des ordres de grandeur mesurés sur des tables de test (100 000 à 1 000 000 lignes) :

| Optimisation | Sans | Avec |
|---|---|---|
| Index sur la colonne filtrée (`user_id`) | ~171 ms | < 0.1 ms (gain > 100x) |
| `(select auth.uid())` au lieu de `auth.uid()` nu | 179 ms | 9 ms |
| Fonction `is_admin()` avec jointure, wrappée en `select` | ~11 000 ms | ~7-10 ms (chiffres légèrement différents selon les relectures de la même source) |
| `has_role()` (jointure + fonction) wrappée en `select` | 178 000 ms | 12 ms |
| Clause `TO authenticated` (évite le traitement des requêtes anonymes) | 170 ms | < 0.1 ms |

Source : [Supabase Docs — RLS Performance and Best Practices](https://supabase.com/docs/guides/troubleshooting/rls-performance-and-best-practices-Z5Jjwv). **Réserve méthodologique** : ce sont des benchmarks internes Supabase sur des jeux de données synthétiques, pas des chiffres garantis pour toute charge de travail — l'ordre de grandeur (gains de x10 à x1000) est cependant cohérent et répété sur plusieurs scénarios documentés, donc le signal directionnel est fiable même si les chiffres précis ne sont pas à prendre au pied de la lettre pour ce projet.

### 2.2 Pourquoi les fonctions non-`STABLE` (ou non wrappées) coûtent cher

- Sans wrapping ni `STABLE`, Postgres réévalue potentiellement la fonction **à chaque ligne candidate** de la table scannée, ce qui explique les écarts de plusieurs ordres de grandeur ci-dessus sur des tables de grande taille. Avec `(select ...)`, le planificateur peut traiter l'appel comme un **sous-plan initial (`initPlan`)** exécuté une seule fois par instruction. Source : [Supabase Docs — RLS Performance and Best Practices](https://supabase.com/docs/guides/troubleshooting/rls-performance-and-best-practices-Z5Jjwv).
- Le principe général de la volatilité `STABLE` documenté par Postgres va dans le même sens : une fonction `STABLE` peut être évaluée une seule fois par instruction plutôt qu'une fois par ligne, et peut même être utilisée dans une condition de scan indexé (ce qu'une fonction `VOLATILE` ne permet pas). Source : [PostgreSQL docs — Function Volatility Categories](https://www.postgresql.org/docs/current/xfunc-volatility.html).
- **Nuance sur l'ordre d'évaluation des policies** : la doc officielle `CREATE POLICY` précise que Postgres impose les conditions de policy **avant** les qualifications de la requête utilisateur, sauf pour les fonctions/opérateurs marqués `LEAKPROOF` qui peuvent être évalués plus tôt (car jugés dignes de confiance de ne pas fuiter d'information via des effets de bord/erreurs). C'est un détail d'optimisation supplémentaire documenté officiellement, distinct du sujet `STABLE`/wrapping, mais qui peut jouer sur le plan d'exécution final. Source : [PostgreSQL docs — CREATE POLICY](https://www.postgresql.org/docs/current/sql-createpolicy.html).

### 2.3 Comparaison factuelle : jointure en base vs claim JWT pré-calculé

- Un claim déjà présent dans le JWT décodé est lu depuis `auth.jwt()` côté Postgres **sans aucune requête à la base** — c'est une lecture en mémoire du token déjà transmis avec la requête HTTP, donc son coût est négligeable comparé à n'importe quelle jointure SQL, même optimisée. Aucune source officielle ne chiffre précisément ce coût (il n'y a pas de "benchmark JWT claim" documenté par Supabase, car ce n'est pas une opération qui touche la base), mais le principe — lecture d'un texte déjà en mémoire vs `select`/jointure sur disque ou cache — est un fait d'architecture non contesté, pas une mesure empirique trouvée dans une source primaire pour ce projet.
- **Ce que montrent concrètement les benchmarks Supabase (section 2.1)** : une fois qu'une fonction `SECURITY DEFINER` de jointure est correctement marquée `stable` et wrappée en `(select ...)`, son coût descend à quelques millisecondes (7-12 ms dans les scénarios testés) — un ordre de grandeur qui reste largement acceptable pour une application de la taille de ce projet (dizaines à quelques centaines d'utilisateurs), et la différence avec un claim JWT (quasi 0 ms) est réelle mais probablement non perceptible à cette échelle. Aucune source officielle Supabase ne fournit cependant un chiffre daté et isolé pour "lecture pure `auth.jwt()` sans jointure" à comparer directement — c'est une inférence raisonnable, pas une mesure recoupée.
- Conclusion factuelle : la doc officielle Supabase ne présente **pas** le choix "jointure via fonction stable vs claim JWT" comme un dilemme de performance à trancher dans l'absolu — son guide RBAC officiel (section 4) recommande le claim JWT principalement pour la **simplicité d'écriture des policies** et parce que c'est le pattern qu'elle documente le plus, pas explicitement pour des raisons de performance chiffrées comparées à une fonction `SECURITY DEFINER` bien optimisée.

---

## 3. Propagation de rôles/permissions custom dans le JWT via Supabase Auth

### 3.1 Mécanisme officiel : Custom Access Token Auth Hook

- Le mécanisme actuel documenté par Supabase pour injecter des claims custom dans un JWT est le **Custom Access Token Auth Hook** : une fonction Postgres (typiquement `public.custom_access_token_hook`), configurée dans le dashboard (Authentication > Hooks) ou via `config.toml` en local, qui reçoit un événement JSONB (`user_id`, `claims` actuels, `authentication_method`) et retourne un objet JSONB de claims modifié. Source : [Supabase Docs — Custom Access Token Hook](https://supabase.com/docs/guides/auth/auth-hooks/custom-access-token-hook).
- Le hook s'exécute *"avant qu'un token ne soit émis"* — la documentation ne précise pas explicitement, en une phrase unique, s'il s'exécute à **chaque** login et **chaque** refresh, mais les claims requis listés incluent `session_id` et la méthode d'authentification peut valoir `token_refresh` parmi les valeurs documentées, ce qui indique que le hook s'exécute bien aux deux occasions (émission initiale et renouvellement). Source : [Supabase Docs — Custom Access Token Hook](https://supabase.com/docs/guides/auth/auth-hooks/custom-access-token-hook). **Réserve méthodologique** : la formulation exacte "s'exécute à chaque refresh" n'a pas été trouvée comme une phrase isolée et non ambiguë dans la doc — c'est une déduction à partir de la liste des valeurs possibles de `authentication_method` (qui inclut `token_refresh`).
- Claims requis que le hook ne peut pas retirer : `iss`, `aud`, `exp`, `iat`, `sub`, `role`, `aal`, `session_id`, `email`, `phone`, `is_anonymous`. Claims optionnels : `jti`, `nbf`, `app_metadata`, `user_metadata`, `amr`. Supabase Auth vérifie leur présence après exécution du hook et renvoie une erreur sinon. Source : [Supabase Docs — Custom Access Token Hook](https://supabase.com/docs/guides/auth/auth-hooks/custom-access-token-hook).
- Le hook peut aussi **bloquer** l'authentification en retournant une erreur avec un code HTTP et un message (utilisé par exemple pour restreindre certains providers SSO) — donc au-delà de l'ajout de claims, il peut servir de point de contrôle d'accès au moment de l'émission du token. Source : [Supabase Docs — Custom Access Token Hook](https://supabase.com/docs/guides/auth/auth-hooks/custom-access-token-hook).

### 3.2 Lecture des claims custom côté RLS avec `auth.jwt()`

- Une fois le claim ajouté par le hook (ex. `user_role`), une policy RLS peut le lire via la fonction `auth.jwt()` fournie par Supabase, qui décode le JWT de la requête courante et expose ses claims en JSONB, typiquement dans une fonction `SECURITY DEFINER` `authorize(permission text)` qui vérifie si le rôle du claim possède la permission demandée (en interrogeant une table `role_permissions`). Source : [Supabase Docs — Custom Claims & Role-based Access Control (RBAC)](https://supabase.com/docs/guides/database/postgres/custom-claims-and-role-based-access-control-rbac).

### 3.3 Guide officiel Supabase RBAC : structure recommandée

C'est la source la plus directement pertinente pour ce projet — Supabase documente un guide RBAC complet ("Custom Claims & Role-based Access Control (RBAC)") structuré ainsi :

- Une table `user_roles` (association `user_id` ↔ `role`, avec une contrainte `unique (user_id, role)` — qui, comme relevé dans une discussion GitHub officielle sur ce guide, **permet en réalité plusieurs rôles par utilisateur**, même si les exemples de fonctions fournis dans le guide traitent un seul rôle par claim (`user_role`, non tableau). Un développeur souhaitant plusieurs rôles doit adapter le format du claim en tableau et les policies en conséquence. Source : [Supabase Docs — Custom Claims & RBAC](https://supabase.com/docs/guides/database/postgres/custom-claims-and-role-based-access-control-rbac), discussion de clarification [supabase/discussions#28756](https://github.com/orgs/supabase/discussions/28756).
- Une table `role_permissions` qui associe un rôle (`app_role` enum, ex. `'admin'`, `'moderator'`) à une permission (`app_permission` enum, ex. `'channels.delete'`, `'messages.delete'`) — un modèle role→permission déjà proche de celui envisagé par la carte #142.
- Une fonction `custom_access_token_hook` qui lit `user_roles` pour l'utilisateur authentifié et ajoute le claim `user_role` au JWT via `jsonb_set()`. Elle nécessite des permissions accordées explicitement au rôle `supabase_auth_admin` (qui exécute le hook) pour lire `user_roles`.
- Une fonction `authorize(requested_permission)` en `SECURITY DEFINER`, utilisée directement dans les `USING`/`WITH CHECK` des policies RLS, qui lit le rôle depuis `auth.jwt() ->> 'user_role'` et vérifie sa présence dans `role_permissions` pour la permission demandée.
- Point de fonctionnement notable explicitement documenté : *"le hook d'accès token modifie uniquement le JWT de l'access token, pas la réponse d'authentification (le payload de session)"* — un client qui veut lire ces claims côté application doit **décoder l'access token lui-même**, ils ne sont pas exposés tels quels dans l'objet `session`/`user` retourné par le SDK. Source : [Supabase Docs — Custom Claims & RBAC](https://supabase.com/docs/guides/database/postgres/custom-claims-and-role-based-access-control-rbac).

### 3.4 Limite de fraîcheur : un changement de permission n'est pas reflété immédiatement

C'est le point le plus documenté par des retours d'expérience et confirmé par les mécaniques officielles de session :

- **Durée de vie par défaut d'un access token Supabase** : 3600 secondes (1 heure), configurable dans les réglages du projet (Dashboard > Auth > Settings, champ JWT expiry). La documentation recommande explicitement de garder la valeur par défaut pour la plupart des applications (des durées plus courtes augmentent la charge serveur et le risque d'erreurs de désynchronisation d'horloge ; des durées plus longues posent un risque de sécurité). Source : [Supabase Docs — User Sessions](https://supabase.com/docs/guides/auth/sessions).
- Le SDK client Supabase rafraîchit automatiquement l'access token **avant expiration** (environ 60 secondes avant, selon la synthèse des sources consultées) via le refresh token, sans action explicite du développeur dans le flux normal. Le hook `custom_access_token_hook` se réexécute à cette occasion — donc une modification de permission en base **finit par se refléter**, mais seulement au prochain rafraîchissement, pas instantanément. Source : synthèse [Supabase Docs — User Sessions](https://supabase.com/docs/guides/auth/sessions) et [Supabase Docs — refreshSession()](https://supabase.com/docs/reference/javascript/auth-refreshsession).
- Une discussion GitHub officielle sur le sujet RBAC confirme explicitement ce comportement attendu et non contourné par défaut : *"quand l'admin retire une ligne de la table `user_roles`, le JWT de l'utilisateur contient toujours le claim custom jusqu'à ce qu'il se déconnecte et se reconnecte"* — expliqué comme une conséquence inhérente à l'architecture JWT (*"une fois émis, on ne peut pas les invalider ou les modifier sans en émettre un nouveau"*). Source : [supabase/discussions#346](https://github.com/orgs/supabase/discussions/346) (discussion communautaire, mais confirmant un fait d'architecture cohérent avec les mécaniques ci-dessus, pas une opinion isolée).
- Le projet a déjà, dans son schéma actuel, un garde-fou équivalent conceptuellement pour `is_admin` (trigger empêchant sa modification via l'app) — mais la question de fraîcheur ne se pose pas de la même façon pour ce garde-fou, puisque `is_admin()` est une fonction `SECURITY DEFINER` qui relit `user.is_admin` à chaque appel de policy (donc à jour immédiatement), **pas** un claim JWT pré-calculé. C'est précisément la différence de compromis à peser entre les deux approches : une fonction qui relit la table en direct est toujours à jour (au prix d'une jointure par requête) ; un claim JWT est quasi gratuit à lire mais reste figé jusqu'au prochain rafraîchissement de token.

### 3.5 Révocation immédiate d'un JWT existant : non supportée nativement

- Un mainteneur Supabase (`J0`) a confirmé officiellement, en clôturant une issue GitHub sur ce sujet précis, que le comportement est **intentionnel** : *"The behaviour described is indeed intended -- logout should revoke all refresh tokens and log out all devices... We will [be] transitioning to use database sessions which might make it easier to allow for management of different sessions on different devices."* Source : [supabase/gotrue#248](https://github.com/supabase/gotrue/issues/248) (issue historique GoTrue, le prédécesseur direct de l'actuel `supabase/auth`).
- Un commentateur de cette même issue cite le README amont de GoTrue (Netlify) : *"This will revoke all refresh tokens for the user. Remember that the JWT tokens will still be valid for stateless auth until they expire."* — confirmant que **seuls les refresh tokens sont révoqués** à la déconnexion ; l'access token déjà émis reste valide jusqu'à son expiration naturelle, quoi qu'il arrive côté base. Source : citation du README `netlify/gotrue` dans [supabase/gotrue#248](https://github.com/supabase/gotrue/issues/248).
- Une issue plus récente et toujours ouverte sur le repo principal documente le même comportement comme non résolu à ce jour, avec en retour de la documentation officielle Supabase Sessions une réponse de type FAQ : *"Most applications rarely need such strong guarantees. Consider adjusting the JWT expiry time to an acceptable value."* — c'est-à-dire que la mitigation officiellement recommandée face à l'absence de révocation immédiate est de **raccourcir la durée de vie du token**, pas d'implémenter une invalidation forcée. Source : [Supabase Docs — User Sessions](https://supabase.com/docs/guides/auth/sessions), issue communautaire associée [supabase/supabase#36354](https://github.com/supabase/supabase/issues/36354). **Réserve méthodologique** : l'issue #36354 elle-même (au moment de cette recherche) ne contient que le rapport du contributeur externe et deux commentaires non-staff, sans confirmation officielle Supabase directement sur ce fil — la confirmation du comportement "intentionnel" citée ci-dessus provient de l'issue historique GoTrue #248, pas de #36354, mais les deux décrivent le même mécanisme sous-jacent (stateless JWT, seul le refresh token est une donnée révocable côté serveur).
- Vérification possible malgré tout côté application : la table `auth.sessions` reste la source de vérité serveur pour une session active (le claim `session_id` du JWT y correspond) — une application qui a un besoin de révocation stricte peut interroger `auth.sessions` à chaque requête sensible (pattern documenté par un contributeur externe sous forme de fonction `pgrst.db_pre_request`, non officiel, à considérer comme un contournement fait maison plutôt qu'une fonctionnalité supportée). Source : proposition communautaire dans [supabase/supabase#36354](https://github.com/supabase/supabase/issues/36354).

---

## 4. Exemples et retours d'expérience concrets d'implémentation RBAC configurable sur Supabase

### 4.1 Guide officiel (déjà détaillé en 3.3)

Le guide [Custom Claims & Role-based Access Control (RBAC)](https://supabase.com/docs/guides/database/postgres/custom-claims-and-role-based-access-control-rbac) reste la source la plus directement actionnable pour ce projet : c'est une implémentation complète et documentée par Supabase elle-même (tables, hook, fonction `authorize()`, exemple de policy), utilisée par l'équipe comme référence pour ce pattern précis.

### 4.2 Discussions GitHub officielles antérieures au guide

- [supabase/discussions#346](https://github.com/orgs/supabase/discussions/346) ("Best way to implement RBAC?") retrace l'évolution de la pensée communautaire **avant** la publication du guide officiel (mars 2024) : trois approches envisagées (colonne de rôle directement sur `auth.users`, table publique avec colonne `role` — risque que l'utilisateur modifie son propre rôle si la policy `UPDATE` n'est pas assez stricte, RLS s'appliquant à la ligne entière et non colonne par colonne —, ou table de mapping séparée en lecture seule/via fonction `SECURITY DEFINER`). La recommandation officielle qui a suivi (claims JWT + Auth Hooks) est explicitement présentée comme la réponse a posteriori à cette discussion.
- [supabase/discussions#28756](https://github.com/orgs/supabase/discussions/28756) documente une ambiguïté relevée dans le guide officiel lui-même (le schéma de table permet plusieurs rôles par utilisateur via sa contrainte `unique(user_id, role)`, mais les fonctions d'exemple fournies ne gèrent qu'un seul rôle par claim) — confirmée par un collaborateur Supabase (`GaryAustin1`) comme une simplification volontaire de l'exemple, pas une limite du modèle sous-jacent.

### 4.3 Articles de la communauté (sources secondaires, à recouper)

- Plusieurs articles tiers (ex. [calvincchan.com — Self-hosted Supabase: Adding Custom Claims Using Auth Hook](https://calvincchan.com/blog/240321_supabase_custom_claim)) documentent des implémentations concrètes du hook en environnement self-hosted, avec des captures de configuration `config.toml`. **Réserve méthodologique** : ce sont des sources secondaires non recoupées avec une validation officielle Supabase pour le détail de leur configuration — utiles pour illustrer la mise en pratique, mais le guide officiel (section 4.1) reste la référence à suivre en priorité en cas de divergence.
- Des dépôts communautaires comme [Sax-Yusuph/supabase-rbac](https://github.com/Sax-Yusuph/supabase-rbac) et [point-source/supabase-tenant-rbac](https://github.com/point-source/supabase-tenant-rbac) proposent des implémentations packagées de RBAC (le second visant explicitement le multi-tenant, proche du besoin multi-équipe de la carte #142) — non audités en détail dans cette recherche, à évaluer séparément si le ticket #145 envisage de s'appuyer sur une librairie tierce plutôt qu'un schéma maison. **Réserve méthodologique** : aucune de ces sources n'est officielle ni auditée par Supabase ; leur mention ici est à titre de pointeur, pas de recommandation.

---

## Synthèse des faits et compromis (pas de recommandation de schéma)

1. **Le pattern actuel du repo (fonction `SECURITY DEFINER` + `stable` qui relit une table à chaque appel de policy) est un pattern officiellement documenté et recommandé par Postgres/Supabase**, y compris pour casser la récursion RLS lors de jointures vers une table de rôles/permissions — passer à un modèle configurable en base (`role`/`permission`/`role_permission`) ne nécessite pas d'abandonner ce pattern, seulement d'étendre la fonction existante pour faire une jointure supplémentaire.
2. **Le coût de performance d'une jointure de policy est maîtrisable et bien documenté** : les benchmarks internes Supabase montrent des gains de x10 à x1000 en combinant `(select ...)`, marquage `stable`, et index sur les colonnes filtrées — descendant à quelques millisecondes même pour des jointures à plusieurs tables sur des tables de 100k-1M lignes. Un claim JWT reste plus rapide en théorie (lecture mémoire pure, zéro requête base), mais l'écart n'est probablement pas perceptible à l'échelle de ce projet, et aucune source officielle ne chiffre ce delta précisément faute de benchmark direct publié pour ce cas.
3. **Un claim JWT custom se propage via le Custom Access Token Auth Hook**, mécanisme officiel documenté avec un guide RBAC complet (tables, fonction hook, fonction `authorize()`) — la source la plus directement transposable trouvée dans cette recherche.
4. **La fraîcheur d'un claim JWT est structurellement limitée** : un changement de permission en base ne se répercute qu'au prochain rafraîchissement du token (par défaut, l'access token expire au bout d'1h, rafraîchi automatiquement par le SDK client peu avant expiration) — jamais instantanément pour un utilisateur déjà connecté avec un token en cours de validité.
5. **Il n'existe pas de mécanisme officiel de révocation immédiate d'un access token déjà émis** : seuls les refresh tokens sont révocables côté serveur (confirmé par un mainteneur Supase sur l'historique GoTrue) ; la mitigation officiellement recommandée est de raccourcir la durée de vie du JWT, pas d'ajouter une invalidation forcée — un contournement existe (vérifier `auth.sessions` à chaque requête sensible) mais n'est pas une fonctionnalité supportée nativement.
6. **Le compromis central à trancher dans le futur ticket #145** est donc : une fonction `SECURITY DEFINER` qui relit la base à chaque policy est toujours à jour mais légèrement plus coûteuse (quelques ms, maîtrisable par index/`stable`/wrapping) ; un claim JWT est quasi gratuit à lire mais peut être obsolète jusqu'à une heure après un changement de permission (ou jusqu'à révocation stricte impossible à forcer immédiatement). Le choix n'est pas non plus binaire — le guide officiel Supabase (RBAC via claims) et le pattern actuel du repo (fonctions `SECURITY DEFINER`) peuvent aussi coexister ou s'hybrider (ex. claim JWT pour un pré-filtre grossier, fonction relisant la base pour la décision fine) ; c'est un des axes que #145 devra évaluer.

---

## Sources principales citées

- https://www.postgresql.org/docs/current/sql-createpolicy.html
- https://www.postgresql.org/docs/current/xfunc-volatility.html
- https://supabase.com/docs/guides/database/postgres/row-level-security
- https://supabase.com/docs/guides/troubleshooting/rls-performance-and-best-practices-Z5Jjwv
- https://github.com/orgs/supabase/discussions/14576
- https://supabase.com/docs/guides/auth/auth-hooks/custom-access-token-hook
- https://supabase.com/docs/guides/database/postgres/custom-claims-and-role-based-access-control-rbac
- https://github.com/orgs/supabase/discussions/346
- https://github.com/orgs/supabase/discussions/28756
- https://supabase.com/docs/guides/auth/sessions
- https://supabase.com/docs/reference/javascript/auth-refreshsession
- https://github.com/supabase/gotrue/issues/248
- https://github.com/supabase/supabase/issues/36354
- https://calvincchan.com/blog/240321_supabase_custom_claim
- https://github.com/Sax-Yusuph/supabase-rbac
- https://github.com/point-source/supabase-tenant-rbac

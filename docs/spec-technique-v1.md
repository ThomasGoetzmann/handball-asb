# Spec technique v1 — gestion de présence (handball, club de Betschdorf)

Consolidation de toutes les décisions prises sur la [carte wayfinder](https://github.com/ThomasGoetzmann/handball-asb/issues/1) (issues #2 à #13). Document de synthèse, prêt à être remis à un développeur pour implémentation — ce n'est pas une nouvelle décision, seulement l'assemblage des décisions déjà actées. Pour le détail du raisonnement derrière chaque choix, suivre les liens vers les tickets correspondants.

Vocabulaire métier ↔ technique : voir [CONTEXT.md](../CONTEXT.md), qui reste la référence pour tout terme du domaine. Ce document ne redéfinit pas le vocabulaire, il l'utilise.

## 1. Portée de la v1

Un seul club (Betschdorf), une seule Équipe Senior **"SM Senior"** (~30 personnes), engagée dans deux compétitions FFHB (**SM1**, **SM2**). Le modèle est prévu pour accueillir d'autres Équipes du même club plus tard, mais rien de plus n'est construit en v1.

Hors scope v1 (voir la carte pour le détail de chaque point) : statistiques de présence sur la saison, notifications/rappels push, sélection explicite des joueurs retenus par Match, messagerie intégrée, export calendrier personnel, gestion multi-club, purge automatique des données de fin de saison.

## 2. Stack technique

Décidé dans [Décider la stack technique](https://github.com/ThomasGoetzmann/handball-asb/issues/3), options comparées dans [Recherche stack/hébergement](https://github.com/ThomasGoetzmann/handball-asb/issues/2).

- **Frontend** : Blazor WebAssembly (PWA), hébergé sur **Azure Static Web Apps (Free)**.
- **Backend** : **Supabase (Free)** — Postgres pour toutes les données du domaine, Auth pour le lien magique (NuGet `Supabase`), Row Level Security comme seul point d'application des règles d'accès (pas de backend intermédiaire).
- **Email lien magique** : SMTP externe gratuit (Resend ou Brevo) branché sur Supabase Auth — *nuance apportée par #8* : ce SMTP externe ne sert en réalité **qu'aux liens de connexion "normaux"** (reconnexion d'un Utilisateur existant, premier compte Admin) ; le flux d'Invitation lui-même n'envoie aucun email (voir §5).
- **Scraper FFHB** : programme C#/.NET console exécuté par un workflow **GitHub Actions** planifié (quotidien, resserré à 6-12h dans les 48h avant un match déjà daté), lisant en priorité l'**iCal officiel FFHB**, repli sur scraping HTML pour les matchs pas encore datés (l'iCal ne liste que les matchs avec une date connue) — voir §6.
- **Mitigation pause Supabase** (free tier suspendu après 7j d'inactivité) : couverte par l'activité régulière du scraping quotidien.

Raisonnement complet (surface d'apprentissage minimale pour un dev C#/.NET sans Blazor ni Supabase, porte de sortie Postgres/PostgREST/GoTrue standard en cas de changement de politique tarifaire) : voir #3, [research/hybrid-stack-facts.md](../.scratch/presence-handball/research/hybrid-stack-facts.md), [research/backend-reliability.md](../.scratch/presence-handball/research/backend-reliability.md).

## 3. Modèle de données (Postgres)

Conçu dans [Concevoir le modèle de données technique](https://github.com/ThomasGoetzmann/handball-asb/issues/7), amendé par [Adapter le modèle Équipe/Match pour plusieurs compétitions](https://github.com/ThomasGoetzmann/handball-asb/issues/13) et par [Décider les règles fines de génération des Entraînements](https://github.com/ThomasGoetzmann/handball-asb/issues/11). Noms de tables/colonnes en anglais, vocabulaire métier en français (voir CONTEXT.md).

### 3.1 Tables

- **`user`** — `id uuid` PK (= `auth.users.id`), `is_admin boolean not null default false`, `display_name text not null unique` (prénom/surnom, pas de nom/prénom séparés).
- **`team`** — `id`, `name`. Plus de référence directe à une page FFHB (déplacée sur `competition`, voir amendement #13).
- **`competition`** — `id`, `team_id` FK **not null** → `team`, `label text` libre (pas d'enum — accueille une future Coupe), `ffhb_url`. RLS : lecture ouverte à tout Utilisateur avec Adhésion active sur l'Équipe, écriture `service_role` uniquement. Gestion strictement manuelle (migration SQL), jamais via l'app — comme `team` et le premier compte Admin.
- **`recurring_slot`** — `id`, `team_id` FK, `weekday`, `start_time`/`end_time` (heures locales Europe/Paris). Une ligne par créneau hebdomadaire (ex. mardi + jeudi 20h00-22h00). *Amendé lors de l'implémentation (issue #17) : `time` unique du schéma initial scindé en `start_time`/`end_time`, pour pouvoir dériver `training.ends_at`.*
- **`membership`** — `id`, `user_id` FK, `team_id` FK, `role enum(player, coach)`, `start_date`, `end_date` nullable (`NULL` = active). Contrainte unique sur `(user_id, team_id, role)` — pas sur `(user_id, team_id)`, pour permettre un joueur-entraîneur (deux Adhésions sur la même Équipe).
- **`training`** — `id`, `team_id` FK, `starts_at timestamptz not null`, `ends_at timestamptz not null` (CHECK `ends_at > starts_at` ; dérivé de `recurring_slot.end_time` pour `source=auto_slot`, saisi par l'Entraîneur/Admin pour `source=manual` — *ajouté lors de l'implémentation, issue #17*), `source enum(auto_slot, manual)`, `cancelled boolean not null default false`. Contrainte unique `(team_id, starts_at)`.
- **`match`** — `id`, `team_id` FK, `competition_id` FK **not null** → `competition`, `starts_at timestamptz` nullable (`NULL` = pas encore fixée), `opponent`, `is_home boolean`, `location`, `ext_match_id` **unique globalement** (= `ext_rencontreId` FFHB, clé de plateforme jamais réutilisée entre compétitions — clé d'upsert du scraper), `source enum(ffhb_scraping, manual)`.
- **`training_cancellation`** — une ligne par plage annulée pour une Équipe : `id`, `team_id` FK, `start_date`, `end_date` (une annulation ponctuelle = plage d'un jour), `reason text not null default 'Entraînement annulé'`, `created_by user_id` FK. Bloque la génération virtuelle dans la plage ; si un `training` était déjà matérialisé dans la plage, il est marqué `cancelled=true` (jamais supprimé).
- **`response`** — `id`, `user_id` FK, `training_id` FK nullable, `match_id` FK nullable (CHECK : exactement un des deux non-null), `value enum(present, absent)` (2 valeurs seulement — "Sans réponse" = absence de ligne), `entered_by_user_id` FK nullable (`NULL` = auto-déclaré), `responded_at timestamptz not null default now()` (horodatage de la dernière écriture réelle de la ligne, resynchronisé par trigger à chaque INSERT/UPDATE — pour retracer quand la personne a effectivement répondu ; *ajouté lors de l'implémentation, issue #17*). Contrainte unique par `(user_id, training_id)` et par `(user_id, match_id)`.
- **`invitation`** — `id`, `email`, `team_id` FK, `role enum(player, coach)`, `invited_display_name`, `status enum(pending, accepted, revoked)`, `claimed_by_user_id` FK nullable → `user` (renseigné une seule fois à la réclamation, §5.2 étape 3 — trace qui a effectivement rejoint, sans remplacer `membership` comme source de vérité de l'appartenance ; *ajouté lors de l'implémentation, issue #17*). Une ligne = un seul couple (Équipe, Rôle) — voir §5. Clé par email et non par `user_id` : la personne invitée n'a généralement pas encore de compte (`user`/`auth.users`) au moment de l'invitation, l'email est le seul identifiant stable disponible à cet instant.
- **Vue `unanswered_response`** — jointure Adhésions actives ⟕ Réponses, pour lister les non-répondants sans anti-join manuel côté appli.

### 3.2 Décisions structurantes

- **`training` et `match` : deux tables séparées** (pas de table/vue `rdv` unifiée — à réévaluer seulement si un besoin réel apparaît). `response` référence l'une ou l'autre via deux FK nullables + CHECK.
- **Pas de table `club`** — un seul club, pas de second envisagé.
- **`response` en création lazy** — pas de matérialisation à l'avance ; évite les incohérences quand la composition de l'Équipe change entre la génération d'un Rdv et sa date.
- **Retrait de `membership` = marquage** (`end_date`), jamais de suppression physique — préserve l'historique des Réponses passées.
- **Rdv manuels autorisés** — Entraîneur de l'Équipe + Admin peuvent créer/modifier/annuler un `training`/`match` (colonne `source`, jamais écrasé par une resynchronisation auto/scraping).
- **Écriture scraper** — clé `service_role` (bypass RLS total), secret GitHub Actions, jamais de policy RLS dédiée.
- **Occurrences d'Entraînement virtuelles** — pas de job de génération périodique : calculées à la volée depuis `recurring_slot`, matérialisées (ligne `training` créée) seulement à la première Réponse reçue.
- **Fuseau horaire** — `starts_at` en `timestamptz` (Postgres normalise en UTC) ; conversion Europe/Paris ↔ UTC via la base IANA (`TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris")`, natif .NET BCL) à chaque calcul, jamais d'offset géré manuellement (DST automatique).
- **Créneau récurrent modifié** — un `training` futur déjà matérialisé (≥1 Réponse) suit le changement de `recurring_slot` (recalcul de `starts_at`) ; l'Entraînement passé n'est jamais affecté.
- **Vacances scolaires/jours fériés** — aucun mécanisme dédié ni intégration d'API externe ; géré au cas par cas via `training_cancellation`.
- **`match.competition_id` not null, `match.team_id` conservé** — un Match appartient à exactement une Compétition mais reste rattaché à l'unique Équipe pour l'audience des Réponses (RLS/scope Adhésion inchangés).

### 3.3 RLS — policies structurelles uniquement

Principe : scope par Adhésion active de l'Utilisateur, bypass total si `is_admin`. **Aucune règle métier évolutive** (génération d'Entraînements, etc.) n'est encodée en RLS ou en fonctions Postgres — ça reste dans le code applicatif/scraper, versionné comme du code normal. Nécessaire malgré la simplicité voulue : la stack (Blazor WASM statique + Supabase, sans backend intermédiaire) fait de RLS le seul point d'application des règles d'accès possible.

- Lecture des données d'une Équipe (`recurring_slot`, `training`, `match`, `competition`, `response`, `membership`) : réservée aux Utilisateurs avec une Adhésion active sur cette Équipe ; Admin voit tout.
- Écriture `training`/`match` (`source=manual`) : Entraîneur de l'Équipe + Admin. Les écritures `auto_slot`/`ffhb_scraping` passent par `service_role`, hors RLS.
- Écriture `membership` (rôle, retrait) : Entraîneur de l'Équipe + Admin.
- Écriture `response` : chacun sur sa propre ligne ; Entraîneur de l'Équipe + Admin peuvent aussi écrire pour un tiers (`entered_by_user_id` renseigné) — affichage à définir à l'implémentation.
- Écriture `recurring_slot`, `training_cancellation` : Entraîneur de l'Équipe + Admin.
- Écriture `competition`, `team` : `service_role` uniquement, jamais via l'app.
- `invitation` : créée/révoquée par Entraîneur (pour sa propre Équipe) ou Admin — détail au §5.

### 3.4 User / Supabase Auth

Pattern standard Supabase : `user.id = auth.users.id` (1:1), pas de table `profiles` séparée.

## 4. Génération des Entraînements

Décidé dans [Décider les règles fines de génération des Entraînements](https://github.com/ThomasGoetzmann/handball-asb/issues/11). Résumé applicatif :

1. Pour afficher les prochains Entraînements, calculer les occurrences virtuelles à la volée depuis `recurring_slot` (pas de ligne `training` tant qu'aucune Réponse n'existe) : `starts_at` depuis `start_time`, `ends_at` depuis `end_time`, en excluant les plages couvertes par `training_cancellation`.
2. À la première Réponse sur une occurrence virtuelle, matérialiser la ligne `training` (`starts_at`/`ends_at` fixés au moment de la matérialisation ; contrainte unique `(team_id, starts_at)` protège contre un double-insert en cas de double-réponse simultanée).
3. Annulation (ponctuelle ou période) : insérer une ligne `training_cancellation` ; si un `training` déjà matérialisé tombe dans la plage, le marquer `cancelled=true` (jamais supprimé — préserve les Réponses déjà données).
4. L'étiquette d'auteur affichée aux joueurs ("Admin {prénom}" / "Entraineur {prénom}") est déduite du flag Admin / Rôle de l'auteur, jamais saisie librement.

## 5. Invitations (Supabase Auth)

Décidé dans [Concevoir le flux technique des Invitations](https://github.com/ThomasGoetzmann/handball-asb/issues/8). Décision structurante : **l'application n'envoie aucun email elle-même** — pas de SMTP externe, pas de Resend/Brevo, pas de configuration DNS pour ce flux.

### 5.1 Flux

1. L'Entraîneur/Admin saisit dans l'app : email, `invited_display_name`, Équipe + Rôle. Une invitation pour deux couples (ex. Joueur SM1 + Entraîneur SM2) crée deux lignes `invitation` (l'UI peut proposer les deux dans un seul formulaire).
2. Le client appelle une **Supabase Edge Function** (JWT de l'appelant). La Function relit la ligne `invitation` visée avec un client Supabase **scopé au JWT de l'appelant** (donc soumis à la policy RLS) — si la lecture réussit, c'est la preuve d'autorisation, pas de logique de rôle dupliquée dans la Function.
3. La Function appelle `supabase.auth.admin.generateLink({ type: 'magiclink', email })` avec un second client **`service_role`** (clé en secret de Function, jamais exposée au navigateur), et renvoie uniquement l'`action_link` généré à l'appelant. `generateLink()` ne déclenche aucun envoi d'email (contrairement à `signInWithOtp`/`inviteUserByEmail`).
4. L'Entraîneur/Admin copie ce lien (bouton "copier") et le transmet lui-même par le canal de son choix (SMS, WhatsApp, email personnel...).
5. Lien à usage unique, expiration = réglage global Supabase "Email OTP expiration" (1h par défaut, jusqu'à 24h configurable).

Flux **uniforme** que l'email corresponde déjà à un `user` existant ou non — toujours créer une ligne `invitation`, jamais de cas particulier (l'email n'est lisible que dans `auth.users`, schéma protégé, sans `service_role`).

### 5.2 Réclamation (Invitation → Adhésion) — code applicatif, à chaque connexion

Pas de trigger Postgres sur `auth.users` (ne se déclenche qu'à la création du compte, pas à une connexion ultérieure). Entièrement en C# (Blazor), exécuté à **chaque connexion** :

1. Si `public.user` n'existe pas encore pour l'id de session → le créer (`display_name` repris de l'Invitation correspondante).
2. Chercher les `invitation` `pending` dont l'email correspond à l'email de la session active.
3. Créer les `membership` correspondantes, marquer ces Invitations `accepted`.

### 5.3 Annulation / renvoi

Entraîneur de l'Équipe ciblée + Admin peuvent révoquer une Invitation `pending` ou régénérer son lien (rappel de la Function).

### 5.4 Sécurité

Le JWT de session est signé par Supabase Auth, non falsifiable côté client. Toute tentative de créer une `invitation` avec un `team_id` où l'appelant n'a pas de vraie ligne `membership` Entraîneur est rejetée par RLS. Un JWT volé reste un risque générique à toute session authentifiée (pas spécifique à l'Invitation) — cohérent avec la tolérance au risque déjà posée pour ce projet ; pas de durcissement supplémentaire (MFA, ré-authentification) jugé nécessaire.

## 6. Scraping FFHB et modèle Match/Compétition

Faisabilité établie dans [Recherche scraping FFHB](https://github.com/ThomasGoetzmann/handball-asb/issues/4), risque CGU tranché dans [Décider l'approche face au risque CGU](https://github.com/ThomasGoetzmann/handball-asb/issues/5), modèle multi-compétitions dans [Adapter le modèle Équipe/Match](https://github.com/ThomasGoetzmann/handball-asb/issues/13).

### 6.1 Sources de données, par ordre de priorité

1. **iCal officiel FFHB** (`https://competition-calendar.ffhandball.fr/c-{competition_id}/s-{season_id}.ics`) — source principale : date, heure, adversaire, salle/adresse/GPS, ~3 Ko par équipe. Fonctionnalité d'export officiellement exposée (bouton "Ajouter les matchs à votre calendrier"), pas du reverse engineering.
2. **Scraping HTML en repli**, pour les Matchs pas encore datés (l'iCal ne liste que les matchs avec une date connue) : JSON server-rendered embarqué dans l'attribut `attributes` du web component `competitions---rencontre-list` (pas de contenu DOM exploitable par sélecteur CSS/XPath, seule l'extraction JSON fonctionne), scrapable en HTTP GET simple, pagination par journée (`.../poule-{id}/journee-{N}/`, 22 journées/saison).
3. **API JSON interne non documentée** — délibérément **non retenue** (réponse chiffrée XOR, signal d'une volonté de ne pas exposer l'accès publiquement) ; à mentionner en toute transparence en cas de contact futur avec la FFHB.

Clé d'identité stable d'un Match : `ext_rencontreId` (colonne `match.ext_match_id`), présent dès la publication même sans horaire connu — unique sur toute la plateforme FFHB toutes compétitions confondues.

### 6.2 Fréquence

Re-scrape quotidien ; resserré à 6-12h dans les 48h précédant un Match déjà daté (report tardif possible). La FFHB met à jour son calendrier par batch nocturne avec un cache CDN d'1h — la correction manuelle d'un Rdv par l'Entraîneur/Admin (Rdv manuel, §3.2) est une exigence fonctionnelle réelle, pas un simple confort.

### 6.3 Pilotage par la table `competition`

Le scraper, à chaque run : `SELECT * FROM competition` (via `service_role`), scrape une page FFHB par ligne (`ffhb_url`), upsert les Matchs (clé `ext_match_id`) avec `team_id`/`competition_id` de la ligne. Ajouter une Coupe = une ligne `competition` insérée en migration, **zéro changement de code**.

### 6.4 Minimisation et risque CGU

Décision : risque résiduel accepté (usage interne, non commercial, club affilié, faible volumétrie, User-Agent identifiable), sans démarche d'autorisation formelle auprès de la FFHB. En contrepartie :

- N'extraire/stocker que ce qui concerne les propres Équipes du club (date, heure, adversaire, domicile/extérieur, lieu) — jamais de classements, actualités ou autre contenu FFHB.
- Pas d'attribution visible dans l'UI principale. Une page "À propos" discrète (mentionnant la source FFHB) reste envisageable plus tard, non engagée pour la v1.
- Purge des données de match en fin de saison : hors scope v1.

## 7. UI par rôle

Prototypé dans [Prototyper l'UI par rôle](https://github.com/ThomasGoetzmann/handball-asb/issues/6), variante A retenue. Prototype jetable (HTML/CSS/JS sans dépendance) sur la branche [`prototype/issue-6-ui-par-role`](https://github.com/ThomasGoetzmann/handball-asb/tree/prototype/issue-6-ui-par-role/prototypes/issue-6-ui-par-role) — **ne pas fusionner tel quel**, sert de référence visuelle/comportementale pour la réimplémentation Blazor.

### 7.1 Disposition retenue

- **En-tête** : filtre d'équipe **Tous / SM1 / SM2** à gauche ; bascule **Joueur/Entraîneur** seulement si l'Utilisateur cumule les deux Adhésions sur le périmètre affiché ; icône **⚙** toujours présente (Préférences pour tous, + Administration si `is_admin`).
- **Onglets bas Entraînement / Match** :
  - *Entraînement* — pas de filtre équipe ni de bascule de rôle (créneau unique partagé, mardi/jeudi 20h00-22h00) ; juste l'horaire et l'état des Réponses.
  - *Match* — pastille équipe (compétition) toujours visible, adresse en lien Maps cliquable, Matchs sans date affichés à part sous les Matchs datés.
- **Réponses** : repliées par défaut (ligne de synthèse "x présents / y absents / z sans réponse", vert/rouge/gris) ; dépliées → tableau détaillé avec les noms. Une fois répondu : "Répondu : Présent/Absent" (coloré) + crayon pour modifier.
- **Préférences (⚙)** : horizon d'affichage des Matchs — 1 mois (défaut) / 3 mois / toute la saison.
- Liste centrale scrollable, en-tête fixe, Rdv triés du plus proche au plus lointain.
- Cadre fluide jusqu'à 480px : usage principal mobile, s'élargit sur PC sans changer de disposition.

### 7.2 Contrainte d'implémentation

Thème (couleurs) et icônes doivent être facilement remplaçables : prévoir des **tokens de thème** (variables CSS ou équivalent) plutôt que des couleurs/icônes en dur ; ne pas coupler la disposition à une bibliothèque d'icônes précise.

### 7.3 Question de domaine laissée ouverte par le prototype

La visibilité des Réponses (noms de qui a répondu quoi) à tous les Adhérents plutôt qu'au seul Entraîneur/Admin a été **implicitement tranchée par la variante retenue** : affichage à tout le monde. Cohérent avec le fait qu'aucune "Sélection d'équipe" n'est construite en v1 (voir §8 — hors scope).

## 8. Déploiement / CI-CD

Décidé dans [Décider l'approche de déploiement/CI-CD](https://github.com/ThomasGoetzmann/handball-asb/issues/9).

- **Flux git** : Pull Requests (même en solo) vers `main`.
- **Déclencheurs** : workflow GitHub Actions généré par défaut par Azure — build+déploiement en *preview environment* à chaque PR (jusqu'à 3 simultanées, plan Free), build+déploiement en prod sur merge/push sur `main`. Aucune personnalisation nécessaire.
- **Environnements** : un seul environnement réel (prod), pas de staging séparé, pas de second projet Supabase. Les *preview environments* Azure restent activés (gratuits) mais servent uniquement à un contrôle **visuel** — même base Supabase que la prod (même clé `anon`), pas de saisie de données de test.
- **Gate avant prod** : aucun — déploiement automatique dès que le merge/push sur `main` réussit.
- **Secrets** :
  - Clé Supabase `anon` : committée en clair dans le repo — cohérent avec sa nature publique, la sécurité repose sur les RLS.
  - Token de déploiement Azure SWA : secret GitHub `AZURE_STATIC_WEB_APPS_API_TOKEN`.
  - Clé `service_role` Supabase (scraper, Edge Function d'Invitation) : secret GitHub, jamais committée.
- **Migrations de schéma** : manuelles (dashboard/CLI Supabase), appliquées **avant** de merger la PR qui en dépend. Convention additive uniquement (nouvelles colonnes/tables, jamais de changement cassant).

## 9. Provisioning du premier compte Admin

Décidé dans [Décider le provisioning du tout premier compte Admin](https://github.com/ThomasGoetzmann/handball-asb/issues/10). Procédure détaillée : [docs/runbooks/premier-admin.md](./runbooks/premier-admin.md).

Résumé : procédure manuelle en 4 étapes (dashboard Supabase Auth + SQL Editor + un appel `curl` ponctuel à l'API Admin) pour créer un compte Admin sans passer par une Invitation. **Décision structurante** : `is_admin=true` reste, pour tout Admin (le premier ou un suivant), une opération manuelle en base — jamais via l'app. Le flux d'Invitation ne porte jamais `is_admin` (seulement Équipe + Rôle). Sert aussi de filet de secours en cas de perte d'accès Admin.

## 10. Hors scope v1 (fog v2)

Décisions explicitement reportées, non exclues architecturalement — voir la carte pour le détail :

- **Statistiques de présence sur la saison.**
- **Notifications/rappels push.**
- **Sélection explicite des joueurs retenus par Match** ([#12](https://github.com/ThomasGoetzmann/handball-asb/issues/12)) — le schéma actuel (un Match par Compétition, une Réponse par Rdv) n'empêche pas d'ajouter plus tard une table `selection` liée à `match`/`user`. En v1, l'Entraîneur s'appuie sur la liste des Présents déjà affichée dans l'app et communique la sélection finale hors app.
- **Messagerie intégrée** — le club utilise déjà un autre outil.
- **Export calendrier de l'app vers un calendrier personnel** (iCal/Google Calendar) — écarté pour éviter des problèmes de synchronisation.
- **Gestion multi-club.**
- **Mécanisme RGPD dédié aux mineurs** — traité hors app.
- **Nettoyage/purge des données de match en fin de saison.**
- **Page "À propos"** (version de l'app, changelog, mention de la source FFHB) — envisagée, non engagée.

## Annexe — index des tickets sources

| Ticket | Sujet |
|---|---|
| [#2](https://github.com/ThomasGoetzmann/handball-asb/issues/2) | Recherche stack technique et hébergement |
| [#3](https://github.com/ThomasGoetzmann/handball-asb/issues/3) | Décision stack technique |
| [#4](https://github.com/ThomasGoetzmann/handball-asb/issues/4) | Recherche scraping FFHB |
| [#5](https://github.com/ThomasGoetzmann/handball-asb/issues/5) | Décision risque CGU scraping |
| [#6](https://github.com/ThomasGoetzmann/handball-asb/issues/6) | Prototype UI par rôle |
| [#7](https://github.com/ThomasGoetzmann/handball-asb/issues/7) | Modèle de données + RLS |
| [#8](https://github.com/ThomasGoetzmann/handball-asb/issues/8) | Flux technique des Invitations |
| [#9](https://github.com/ThomasGoetzmann/handball-asb/issues/9) | Déploiement / CI-CD |
| [#10](https://github.com/ThomasGoetzmann/handball-asb/issues/10) | Provisioning premier Admin |
| [#11](https://github.com/ThomasGoetzmann/handball-asb/issues/11) | Règles de génération des Entraînements |
| [#12](https://github.com/ThomasGoetzmann/handball-asb/issues/12) | Sélection d'équipe/renfort (hors scope v1) |
| [#13](https://github.com/ThomasGoetzmann/handball-asb/issues/13) | Modèle Équipe/Compétition/Match |

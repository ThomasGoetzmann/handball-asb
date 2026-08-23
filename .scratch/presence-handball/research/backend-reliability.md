# Recherche : fiabilité backend (Supabase vs PocketBase auto-hébergé)

Date de la recherche : 2026-08-23
Contexte : éclairer le ticket GitHub #3 "Décider la stack technique" (repo `handball-asb`), pour une petite app associative (~30-125 utilisateurs, budget <2€/mois). Ce document rapporte des faits sourcés, **sans trancher** entre les options.

---

## 1. Supabase : fiabilité et pérennité comme fournisseur

### Historique de l'entreprise et financement

- Fondée en **janvier 2020** par Paul Copplestone et Ant Wilson (passés par le programme Entrepreneur First à Singapour), promotion Y Combinator Summer 2020.
  Source : recherches secondaires agrégeant l'origine (stacksync.com, Contrary Research) — pas de page "About/histoire" officielle datée trouvée, à prendre avec cette réserve.
- Levées de fonds (dates et montants confirmés par les billets de blog officiels Supabase quand disponibles) :
  - **Seed** : 6 M$ (déc. 2020)
  - **Série A** : 30 M$, menée par Coatue (sept. 2021)
  - **Série B** : 80 M$ (avril/mai 2022, total cumulé ~116 M$), menée par Felicis / Lightspeed — voir [supabase.com/blog/supabase-series-b](https://supabase.com/blog/supabase-series-b)
  - **Série C** : 80 M$ (août/sept. 2024), Craft Ventures et Peak XV Partners, valorisation ~900 M$
  - **Série D** : ~200 M$ (mars/avril 2025), menée par Accel, valorisation ~2 Md$
  - **Série E** : ~100 M$ (2025, tour "insiders"), Accel/Peak XV + Figma comme nouvel investisseur, valorisation pré-money ~5 Md$ — [supabase.com/blog/supabase-series-e](https://supabase.com/blog/supabase-series-e)
  - **Série F** : **500 M$** (juin 2026), menée par GIC, valorisation pré-money ~10 Md$, avec Stripe, Georgian et Salesforce Ventures comme nouveaux entrants — [supabase.com/blog/supabase-series-f](https://supabase.com/blog/supabase-series-f), confirmé par [CNBC, 4 juin 2026](https://www.cnbc.com/2026/06/04/database-startup-supabase-raises-500-million-10point5-billion-valuation.html)

  Conclusion factuelle : Supabase a levé des tours de financement croissants et rapprochés (environ un tour majeur par an depuis 2022, accélération en 2025-2026), avec des investisseurs de premier plan (Accel, Coatue, Y Combinator, GIC, Stripe). Cela indique une trésorerie confortable à court/moyen terme, mais reste un profil "startup VC-backed" dont le modèle économique final n'est pas encore prouvé rentable (pas de données de rentabilité trouvées dans les sources primaires consultées).

### Changements de tarification / limites du tier gratuit dans le temps

D'après le changelog officiel ([supabase.com/changelog](https://supabase.com/changelog)), plusieurs évolutions relevées, avec dates :

- **26 août 2024** : passage à une facturation horaire au prorata (disque provisionné, IPv4, custom domain, PITR) — changement de mécanique de facturation, pas directement le tier gratuit.
- **Mars 2025** : quota de MAU (Monthly Active Users) via Auth tiers pour le Free plan **augmenté** à 50 000 MAU (Pro/Team à 100 000) — évolution favorable.
- **Janvier 2025** : la limite de taille de base (0.5 GB) s'applique désormais **par projet actif** plutôt que par organisation — assouplissement.
- **Août 2025** : split de l'egress en deux tarifs (cache vs origine), egress cache 3x moins cher.
- **Juin 2026** : restriction annoncée — les nouveaux projets Free utilisant le SMTP par défaut de Supabase **ne peuvent plus personnaliser les templates d'e-mail d'authentification**. C'est un exemple concret de resserrement du tier gratuit.
- **1er février 2026** : durcissement de la politique de pause — les projets Free inactifs sont désormais **mis en pause après 1 semaine d'inactivité** (au lieu d'un délai plus long auparavant, non confirmé précisément par source primaire datée). Limite actuelle : **2 projets actifs max** sur le tier Free ; projets en pause illimités mais données conservées jusqu'à reprise manuelle.

Limites actuelles du tier Free (constatées sur [supabase.com/pricing](https://supabase.com/pricing), consulté via recherche le 2026-08-23) : 500 MB base de données, 1 GB stockage fichiers, 5 GB egress, 50 000 MAU, 500 000 invocations Edge Functions, 2 projets actifs max, pas de sauvegardes automatiques, pas de SLA, pas de SSO.

**Constat global** : le tier gratuit a connu à la fois des assouplissements (MAU, limite par projet) et des resserrements (pause après 1 semaine au lieu d'un délai plus long, restriction template email pour Free+SMTP par défaut à partir de juin 2026). Il n'y a pas eu de suppression brutale et non annoncée du tier gratuit lui-même (contrairement à ce qu'on observe sur Oracle Cloud, voir section 2). Les changements sont documentés dans un changelog public officiel, ce qui est un point positif de transparence.

Des dépréciations de fonctionnalités techniques (versions Postgres 12/13/14, extensions timescaledb/plv8/plls/plcoffee/pgjwt sur PG17, PgBouncer, LinkedIn/Slack OAuth v1, versions Node.js/TypeScript) montrent un rythme de dépréciation actif mais annoncé à l'avance via changelog, plutôt qu'un signe d'instabilité de l'entreprise.

### Stabilité / incidents

- Statuspage officielle : [status.supabase.com](https://status.supabase.com/) et historique [status.supabase.com/history](https://status.supabase.com/history).
- **Incident majeur documenté** : 12-13 février 2026, panne de **3h42** sur la région us-east-2 (Ohio) affectant Postgres, Auth, Data APIs, Edge Functions, Storage, Realtime — cause : un déploiement d'un service de monitoring interne a activé par erreur la fonctionnalité AWS "VPC Block Public Access" au niveau régional, bloquant tout le trafic internet gateway de la région. Post-mortem officiel publié : [supabase.com/blog/supabase-incident-on-february-12-2026](https://supabase.com/blog/supabase-incident-on-february-12-2026). Point positif : post-mortem détaillé et public.
- Un outil tiers de monitoring (StatusGator, non officiel) rapporte environ 36 incidents sur les 90 derniers jours avant la recherche (14 majeurs, 22 mineurs), durée médiane 2h29 — **donnée à prendre avec prudence car source secondaire agrégée**, pas vérifiée directement sur la statuspage officielle avec la même méthodologie.
- Un incident régional signalé (accès UAE dégradé début-mi septembre 2025) mentionné dans les résultats de recherche mais sans post-mortem officiel identifié dans cette recherche.

**Conclusion factuelle** : Supabase a un historique d'incidents rendu public et documenté (transparence via statuspage + post-mortems), mais aussi un volume d'incidents non négligeable selon un tiers de monitoring. Pas de "SLA garanti" sur le tier gratuit.

### Comparaison rapide avec Firebase (Google)

- Firebase existe depuis 2011 (racheté par Google en 2014), adossé à l'infrastructure Google Cloud — antériorité et assise financière bien supérieures à Supabase.
- Tier gratuit "Spark" actuel : Auth 50k MAU, Firestore 1 GiB + 50k lectures/jour, Cloud Functions 2M invocations/mois, Hosting, Analytics, Crashlytics.
- Changement notable et récent : **Cloud Storage retiré du plan Spark depuis le 3 février 2026** — création/maintien d'un bucket de stockage nécessite désormais un compte de facturation lié (plan Blaze), alors que ce n'était pas le cas avant cette date. C'est un exemple concret et récent de resserrement du tier gratuit chez un acteur adossé à un grand groupe.
- Autre signal : fermeture de Firebase Studio (ex-Project IDX) le 19 mars 2026 (IDE cloud et génération de code IA arrêtés) — dépréciation d'un produit périphérique, pas du cœur BaaS.
- Sources : agrégats non-officiels consultés (agentdeals.dev, supertokens.com, back4app.com) faute d'avoir trouvé une annonce officielle Google Firebase datée dans le temps imparti — **à vérifier sur firebase.google.com/support/releases ou le blog officiel Firebase si une décision doit s'appuyer dessus**.

**Constat** : être adossé à un grand groupe (Google/Firebase) n'empêche pas des resserrements du tier gratuit (retrait de Cloud Storage du plan gratuit en 2026). Aucun des deux fournisseurs (Supabase, Firebase) n'offre une garantie absolue de stabilité des conditions gratuites dans le temps.

---

## 2. PocketBase (auto-hébergé) + hébergement gratuit à long terme

### Authentification passwordless par email

- Confirmé dans la documentation officielle ([pocketbase.io/docs/authentication/](https://pocketbase.io/docs/authentication/)) : PocketBase supporte nativement un mécanisme **OTP (One-Time Password) par e-mail**, activable indépendamment par collection, **distinct** de l'auth OAuth2 et de l'auth email+mot de passe.
- Fonctionnement : l'utilisateur soumet son email → un `otpId` est renvoyé (y compris si l'email n'existe pas, protection anti-énumération) → l'utilisateur saisit le code OTP (8 chiffres par défaut) reçu par email pour s'authentifier. Le template d'email peut être personnalisé pour inclure une URL contenant le code (comportement proche d'un "magic link").
- Sur validation OTP réussie, l'email est automatiquement marqué "vérifié". Les OTP sont supprimés après usage.
- Réserve de sécurité documentée : l'OTP seul (codes numériques 0-9) est jugé moins sûr et PocketBase recommande de le combiner avec une autre méthode et/ou du MFA pour des cas sensibles.

**Constat factuel** : oui, l'authentification passwordless par email est nativement supportée par PocketBase (pas seulement OAuth2 ou mot de passe), via son option OTP de collection.

### Maturité du projet

- Dépôt officiel : [github.com/pocketbase/pocketbase](https://github.com/pocketbase/pocketbase) — **~60,8k étoiles GitHub** (consulté le 2026-08-23).
- Avertissement explicite dans le README officiel : *"Please keep in mind that PocketBase is still under active development and therefore full backward compatibility is not guaranteed before reaching v1.0.0."* → projet **toujours en pré-v1.0.0**, compatibilité descendante non garantie entre versions mineures.
- Rythme de release : très actif, releases environ toutes les 1 à 2 semaines (ex. v0.40.0, v0.39.11, v0.39.10, v0.39.9, v0.39.8 entre fin juillet et fin août — nota : les dates exactes de version relevées dans cette recherche datent de 2024 dans les métadonnées récupérées, ce qui suggère soit un cache de la page GitHub soit une confusion de date dans l'outil de fetch utilisé ; **à revérifier directement sur github.com/pocketbase/pocketbase/releases au moment de la décision** pour avoir la version et la date exactes en vigueur le jour J). Le projet maintient aussi une branche de compatibilité parallèle (ex. série 0.22.x) pour des correctifs rétroportés.

**Constat factuel** : projet mature en usage (60k+ stars, cadence de release soutenue, communauté active) mais **officiellement pas encore v1.0**, avec un risque de breaking changes assumé par les mainteneurs eux-mêmes dans le README.

### Hébergement gratuit à long terme (VM persistante)

PocketBase n'étant pas serverless, il faut une machine qui tourne en continu (pas de "scale to zero" gratuit possible comme sur certains PaaS serverless).

**Oracle Cloud "Always Free" (Ampere A1 / ARM)** :
- Spécifications officielles actuelles ([docs.oracle.com — Always Free Resources](https://docs.oracle.com/en-us/iaas/Content/FreeTier/freetier_topic-Always_Free_Resources.htm), consulté 2026-08-23) : **2 OCPU et 12 GB de RAM** au total (répartissables en une VM de 2 OCPU/12 GB ou deux VM de 1 OCPU/6 GB chacune), **1 500 heures OCPU et 9 000 GB-heures gratuites par mois** (équivalent à faire tourner 2 OCPU/12 GB 24h/24), **200 GB de stockage bloc** partagés entre toutes les instances, bande passante sortante gratuite (10 TB selon une source secondaire, à confirmer sur la doc tarifaire officielle). Une instance peut être réclamée par Oracle si son utilisation (CPU, réseau, mémoire) reste sous 20% en 95e percentile pendant 7 jours consécutifs (anti-abus des VM inactives).
- **Fait majeur et directement pertinent pour la fiabilité à long terme** : Oracle a **silencieusement réduit de moitié** cette offre Always Free le **15 juin 2026**, passant de 4 OCPU/24 GB (3 000 h OCPU / 18 000 GB-heures) à 2 OCPU/12 GB (1 500 h OCPU / 9 000 GB-heures) actuels — **sans annonce publique** (pas de billet de blog, pas d'email proactif). Les développeurs ont découvert le changement en constatant l'arrêt de leurs instances ou en remarquant la documentation mise à jour. Source : [InfoQ, juillet 2026 — "Oracle Quietly Halves Free Tier Ampere A1 Compute Limits with No Public Announcement"](https://www.infoq.com/news/2026/07/oracle-cloud-free-tier-limits/). Des agents support Oracle ont confirmé par email (pas par communication publique officielle) que les comptes Pay-As-You-Go conservaient les anciennes limites 4/24, contrairement aux comptes strictement "Always Free" — mais Oracle n'a jamais publié de clarification officielle publique à ce sujet, laissant les utilisateurs dépendre de captures d'écran d'échanges avec le support plutôt que d'une politique publiée. Autre point de risque relevé : une instance déjà existante ne peut être recréée qu'aux nouvelles limites réduites si elle est terminée — un utilisateur perd donc définitivement l'accès aux anciennes limites en cas d'incident nécessitant une recréation de VM.

**Alternatives comparées** :
- **Fly.io** : plus de tier gratuit permanent pour une VM persistante d'après la documentation tarifaire officielle consultée ([fly.io/docs/about/pricing/](https://fly.io/docs/about/pricing/)) — l'option la moins chère pour une machine "always-on" est de l'ordre de **~2 $/mois** pour une configuration `shared-cpu-1x` à 256 MB RAM (prix région Amsterdam, variable selon la région). Il existait auparavant une offre gratuite, supprimée depuis (mentionné en filigrane par une section "Discontinued Plans" dans la doc, sans détail précis trouvé sur la date exacte de suppression dans cette recherche — **secondaire non confirmé, à vérifier séparément**).
- **VPS classique (Hetzner)** : le moins cher démarre autour de **4,15-5,49 €/mois** (offre CX23, ~4 GB RAM / 40 GB SSD / 20 TB trafic selon sources agrégées de comparateurs, pas la page tarifaire officielle Hetzner elle-même consultée directement) — au-dessus du budget cible de <2€/mois du projet à lui seul.

**Avis sur la fiabilité à long terme d'Oracle Cloud Always Free** : le changement de juin 2026 documenté ci-dessus constitue une preuve factuelle récente que le risque évoqué dans la question ("Oracle pourrait aussi changer sa politique") **s'est déjà matérialisé**, et ce sans préavis ni communication officielle transparente — un comportement plus abrupt que celui observé chez Supabase (qui documente ses changements dans un changelog public) ou même Firebase (dont le retrait de Cloud Storage du plan gratuit a eu une date de bascule connue, même si l'annonce officielle n'a pas été vérifiée dans le détail ici). Le risque n'est donc pas seulement théorique mais avéré : une offre "gratuite à vie" (« Always Free ») chez Oracle peut être réduite unilatéralement, avec un historique déjà négatif en matière de communication. Pour une association qui dépendrait de cette VM comme brique d'infrastructure critique, ce point mérite d'être noté comme un vrai facteur de risque à moyen terme, même si — au 2026-08-23 — l'offre réduite (2 OCPU / 12 GB) reste largement suffisante en ressources pour ~30-125 utilisateurs d'une petite app associative.

---

## Points clés à retenir

- **Supabase** : société VC-backed fondée en 2020, six tours de financement en six ans (jusqu'à une Série F de 500 M$ en juin 2026, valorisation ~10 Md$), investisseurs de premier plan (Accel, Coatue, GIC, Stripe). Changelog public documentant les évolutions du tier gratuit : certaines favorables (hausse quota MAU, limite par-projet), d'autres défavorables (pause après 1 semaine d'inactivité depuis février 2026, restriction template email depuis juin 2026). Incident majeur documenté et post-mortem public (panne de 3h42 le 12-13 février 2026, région us-east-2). Pas de SLA sur le tier gratuit.
- **Firebase** (référence de contexte) : bien plus ancien (2011) et adossé à Google, mais a lui aussi resserré son tier gratuit récemment (retrait de Cloud Storage du plan Spark depuis le 3 février 2026) — être adossé à un grand groupe ne garantit pas l'absence de resserrement du tier gratuit.
- **PocketBase** : authentification OTP par email nativement supportée, indépendante d'OAuth2 et du mot de passe, avec réserve de sécurité documentée sur l'OTP seul. Projet actif (~60,8k étoiles GitHub, releases fréquentes) mais **officiellement pré-v1.0.0**, compatibilité descendante non garantie par les mainteneurs eux-mêmes.
- **Oracle Cloud Always Free (Ampere A1)** : spécifications actuelles = 2 OCPU / 12 GB RAM / 200 GB stockage bloc (chiffres officiels au 2026-08-23). **Fait avéré et récent** : Oracle a réduit ces limites de moitié (depuis 4 OCPU/24 GB) le 15 juin 2026, sans annonce publique officielle — preuve concrète que le tier "gratuit à vie" n'est pas à l'abri d'un changement de politique unilatéral et mal communiqué.
- **Alternatives d'hébergement pour PocketBase** : Fly.io n'a plus de tier gratuit permanent pour une VM persistante (option la moins chère ~2 $/mois) ; un petit VPS Hetzner démarre à ~4-5,50 €/mois, au-dessus du budget cible <2€/mois.
- Réserves méthodologiques : plusieurs chiffres (dates exactes de release PocketBase, tarif Hetzner exact, historique Firebase pré-2026, volumétrie d'incidents Supabase via StatusGator) proviennent de sources secondaires ou d'outils tiers non vérifiés directement sur la source primaire dans le temps imparti à cette recherche, et sont signalés comme tels ci-dessus.

## Sources principales citées

- https://supabase.com/blog/supabase-series-b
- https://supabase.com/blog/supabase-series-e
- https://supabase.com/blog/supabase-series-f
- https://www.cnbc.com/2026/06/04/database-startup-supabase-raises-500-million-10point5-billion-valuation.html
- https://supabase.com/pricing
- https://supabase.com/changelog
- https://status.supabase.com/
- https://status.supabase.com/history
- https://supabase.com/blog/supabase-incident-on-february-12-2026
- https://pocketbase.io/docs/authentication/
- https://github.com/pocketbase/pocketbase
- https://docs.oracle.com/en-us/iaas/Content/FreeTier/freetier_topic-Always_Free_Resources.htm
- https://www.infoq.com/news/2026/07/oracle-cloud-free-tier-limits/
- https://fly.io/docs/about/pricing/

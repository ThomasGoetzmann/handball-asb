# handball-asb

App de gestion de présence pour les équipes de handball du club de Betschdorf.

## Suivi du projet

- Le travail de planification est suivi via **wayfinder** sur les issues GitHub de ce repo (label `wayfinder:map`), ses tickets sont ses sub-issues.
- Vocabulaire du domaine : [CONTEXT.md](./CONTEXT.md).
- Règles de style de code (notamment les commentaires) : [CODING_GUIDELINES.md](./CODING_GUIDELINES.md).
- Apparence (feuilles de style, pièges, captures d'écran) : [STYLE_GUIDELINES.md](./STYLE_GUIDELINES.md). Le lire avant de toucher au CSS ou au balisage.
- Règles de test (structure, assertions) : [TESTING_GUIDELINES.md](./TESTING_GUIDELINES.md).
- Niveau de qualité chiffré (couverture, sécurité, architecture) : [CONSTRAINTS.md](./CONSTRAINTS.md). Le lire avant d'écrire du code, et ne pas l'affaiblir pour faire passer un changement.

## Langue

- Application et documentation (UI, CONTEXT.md, commentaires, issues) : **français**.
- Termes techniques (noms de tables/colonnes, code, identifiants) : **anglais**. Le lien entre un terme métier et son équivalent technique est documenté dans [CONTEXT.md](./CONTEXT.md) (annotation `_(technique : ...)_` sous chaque terme concerné).

## Développeur principal (Thomas)

- Profil C#/.NET senior. Pas d'expérience préalable avec Blazor, Supabase, ou Row Level Security — appris pendant ce projet.
- Priorise la **simplicité et la maintenabilité** sur la nouveauté technologique : apprendre est bienvenu si ça reste le choix le plus simple, pas un objectif en soi.
- Veut pouvoir **intervenir manuellement dans le code** et comprendre l'architecture — éviter les solutions "boîte noire" ou trop magiques.
- Préfère une solution existante/éprouvée à du développement maison quand c'est raisonnable (ex. auth), mais est à l'aise avec du code maison si nécessaire.
- Tolérance au risque de sécurité faible à modérée pour ce projet : ce n'est pas une app à enjeux critiques. Ne pas sur-ingénierer la sécurité.
- Sur les fournisseurs tiers (hébergement/backend) : préfère un service géré, mais veut une **porte de sortie réaliste** en cas de changement de politique tarifaire — d'où la préférence pour des briques open-source/standards (ex. Supabase = Postgres/PostgREST/GoTrue) plutôt que du propriétaire fermé.

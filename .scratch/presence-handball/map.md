# Carte : Application de gestion de présence (handball, club de Betschdorf)

## Destination

Un spec technique complet — architecture, modèle de données, écrans par rôle (Joueur / Entraîneur / Admin), approche de scraping des matchs FFHB, hébergement — pour la v1 de l'application de gestion de présence du club de **Betschdorf** (équipes **SM1** et **SM2**, ~30 personnes), prêt à être remis à un développeur (potentiellement toi-même) pour implémentation.

## Notes

- Vocabulaire du domaine : voir [CONTEXT.md](../../CONTEXT.md) à la racine du repo (Club, Équipe, Utilisateur, Adhésion, Rôle, Admin, Rdv, Entraînement, Match, Créneau récurrent, Réponse, Invitation).
- Selon le ticket, appeler le Skill `research` (faits externes), `prototype` (UI/comportement), ou `grilling` + `domain-modeling` (décisions/vocabulaire).
- Contraintes standing :
  - Hébergement visé : gratuit ou **< 2€/mois** ; une option payante reste envisageable si nécessaire, mais à éviter dans un premier temps.
  - Développeur principal : profil **C#/.NET**, ouvert à d'autres stacks.
  - Cible : club unique (Betschdorf), équipes SM1 et SM2 en v1, modèle prévu pour accueillir d'autres équipes du même club plus tard.
  - Pages FFHB de référence pour le scraping :
    - [SM1](https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-02-2e-division-territoriale-masculins-32548/)
    - [SM2](https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-04-4e-division-territoriale-masculins-32568/)

## Decisions so far

- [Recherche : options de stack technique et d'hébergement (<2€/mois)](issues/01-recherche-stack-hebergement.md) : deux options viables sous 2€/mois (Blazor WASM+Azure vs Next.js/SvelteKit+Supabase) ; recommandation Blazor WASM + Azure Static Web Apps/Functions pour le coût nul fiable et l'absence de montée en compétence — reste à trancher formellement dans le ticket "Décider la stack technique".

## Not yet specified

- **Modèle de données technique détaillé** (schéma tables/collections, relations) — dépend du choix de stack (ticket "Décider la stack technique").
- **Flux technique d'authentification** (implémentation des Invitations par lien magique : génération, expiration, envoi d'email) — dépend du choix de stack.
- **Détails d'hébergement/déploiement concret** (CI/CD, environnements) — probablement réglé en même temps que le choix de stack.
- **Règles fines de génération des Entraînements** (gestion des vacances scolaires, jours fériés, fuseau horaire) — à préciser une fois le modèle de Créneau récurrent posé techniquement.
- **Consolidation finale** : une fois toutes les décisions ci-dessus prises, rédiger le spec technique final consolidé qui les rassemble (tâche de synthèse, pas une décision).

## Out of scope

- **Statistiques de présence sur la saison** — envisagé pour une itération v2 future ; pas exclu architecturalement, simplement hors de cette carte.
- **Notifications/rappels push** — envisagé pour une itération v2 future ; même remarque.
- **Messagerie intégrée** — le club utilise déjà un autre outil de messagerie.
- **Export calendrier (iCal/Google Calendar)** — écarté pour éviter des problèmes de synchronisation.
- **Gestion multi-club** — un seul club (Betschdorf) est garanti, pas de multi-tenant.
- **Mécanisme RGPD dédié aux mineurs** (consentement parental spécifique à l'app) — traité hors app, comme pour le reste de l'activité du club ; comptes standards pour tous.

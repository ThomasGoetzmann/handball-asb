# Schéma de données v1 — diagramme

Vue d'ensemble des tables créées par [supabase/migrations/20260825000000_init_schema.sql](../supabase/migrations/20260825000000_init_schema.sql) (issue #17), à mettre à jour à la main si une future migration change le schéma. Le détail colonne par colonne et le raisonnement RLS restent dans [spec-technique-v1.md](./spec-technique-v1.md) §3 et dans les commentaires du fichier de migration — ce diagramme ne montre que la structure (tables, colonnes, relations), pas les policies RLS ni la vue `unanswered_response`.

```mermaid
erDiagram
    AUTH_USERS {
        uuid id PK
    }

    USR {
        uuid id PK
        boolean is_admin
        text display_name
    }

    TEAM {
        uuid id PK
        text name
    }

    COMPETITION {
        uuid id PK
        uuid team_id FK
        text label
        text ffhb_url
    }

    RECURRING_SLOT {
        uuid id PK
        uuid team_id FK
        smallint weekday
        time start_time
        time end_time
    }

    MEMBERSHIP {
        uuid id PK
        uuid user_id FK
        uuid team_id FK
        text role
        date start_date
        date end_date
    }

    TRAINING {
        uuid id PK
        uuid team_id FK
        timestamptz starts_at
        timestamptz ends_at
        text source
        boolean cancelled
    }

    MATCH {
        uuid id PK
        uuid team_id FK
        uuid competition_id FK
        timestamptz starts_at
        text opponent
        boolean is_home
        text location
        text ext_match_id
        text source
    }

    TRAINING_CANCELLATION {
        uuid id PK
        uuid team_id FK
        date start_date
        date end_date
        text reason
        uuid created_by FK
    }

    RESPONSE {
        uuid id PK
        uuid user_id FK
        uuid training_id FK
        uuid match_id FK
        text value
        uuid entered_by_user_id FK
        timestamptz responded_at
    }

    INVITATION {
        uuid id PK
        text email
        uuid team_id FK
        text role
        text invited_display_name
        text status
        uuid claimed_by_user_id FK
    }

    AUTH_USERS ||--|| USR : "id = id (1:1)"
    TEAM ||--o{ COMPETITION : "engagée dans"
    TEAM ||--o{ RECURRING_SLOT : "porte"
    TEAM ||--o{ MEMBERSHIP : "regroupe"
    TEAM ||--o{ TRAINING : "programme"
    TEAM ||--o{ MATCH : "dispute (audience Réponses)"
    TEAM ||--o{ TRAINING_CANCELLATION : "annule"
    TEAM ||--o{ INVITATION : "cible"
    COMPETITION ||--o{ MATCH : "regroupe"
    USR ||--o{ MEMBERSHIP : "détient"
    USR ||--o{ RESPONSE : "répond (user_id)"
    USR ||--o{ RESPONSE : "saisit pour un tiers (entered_by_user_id)"
    USR ||--o{ TRAINING_CANCELLATION : "annule (created_by)"
    USR ||--o{ INVITATION : "réclame (claimed_by_user_id)"
    TRAINING ||--o{ RESPONSE : "sollicite"
    MATCH ||--o{ RESPONSE : "sollicite"
```

## Notes de lecture

- `USR` = table `user`, `AUTH_USERS` = `auth.users` (Supabase Auth) — noms d'entité Mermaid renommés pour éviter tout conflit avec le mot réservé `USER` (SQL *et* certains parseurs Mermaid).
- `response.training_id` et `response.match_id` sont tous les deux nullables : une contrainte `CHECK` impose qu'exactement l'un des deux soit renseigné (une Réponse porte sur un Entraînement *ou* un Match, jamais les deux) — non représentable directement en flèches ER, voir la migration.
- `match.team_id` est conservé en plus de `match.competition_id` : un Match appartient à une seule Compétition, mais reste rattaché à l'unique Équipe pour l'audience des Réponses/RLS (issue #13).
- `training.source` (`auto_slot`/`manual`) et `match.source` (`ffhb_scraping`/`manual`) ne sont pas des FK mais bornent qui peut écrire la ligne (RLS) — voir migration.
- Aucune table `club` : un seul club, codé en dur (pas de multi-tenant).
- `invitation.claimed_by_user_id` est nullable et n'est renseigné qu'une fois, à la réclamation — `invitation` reste par ailleurs liée par `email` (pas par FK `user_id`) car la personne invitée n'a le plus souvent pas encore de compte au moment de l'invitation.
- `response.responded_at` est resynchronisé par trigger à chaque écriture (INSERT/UPDATE), jamais une valeur fournie par le client.

# Architecture

```mermaid
flowchart LR
    App["Blazor WebAssembly<br/>(Azure Static Web Apps)"]
    DB[("Postgres + RLS<br/>(Supabase)")]
    Fn["Edge Functions"]
    Scraper["Scraper<br/>(GitHub Actions)"]
    FFHB["Site FFHB"]
    App -->|lecture et écriture| DB
    App -->|actions privilégiées| Fn
    Fn --> DB
    Scraper --> FFHB
    Scraper --> DB
```

## Pas de serveur applicatif

L'application s'exécute dans le navigateur et parle directement à Supabase. Le code client n'est donc pas une barrière : les règles d'accès sont portées par la base, avec la Row Level Security. Un bouton masqué dans l'interface est un confort, la policy est la protection.

Toutes les décisions d'accès étendu passent par `has_permission` (voir [ADR 0001](../adr/0001-rbac-role-permission-schema.md)).

## Quand passer par une Edge Function

Pour ce qui exige la clé `service_role` ou un secret : créer, bloquer ou supprimer un Utilisateur, vérifier un mot de passe, envoyer une notification push, déclencher le scraper.

La Connexion se fait par email seul par défaut, avec un mot de passe facultatif ([ADR 0002](../adr/0002-mot-de-passe-facultatif-par-utilisateur.md)).

## Le scraper à part

Les Matchs viennent de la FFHB, qui n'est pas maîtrisée. Un programme console planifié isole cette fragilité : s'il échoue, l'application continue de fonctionner et un Match peut être corrigé à la main. Détails dans son [README](../../src/HandballAsb.Scraper/README.md).

## Organisation du code

`Pages`, `Components` et `Layout` n'appellent pas Supabase directement, ils passent par un service. Ces règles sont vérifiées par des tests d'architecture ([CONSTRAINTS.md](../../CONSTRAINTS.md)).

## Choix des briques

Des services gérés pour limiter l'exploitation, et des standards ouverts (Postgres, PostgREST, GoTrue) pour garder une porte de sortie.

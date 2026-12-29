# Déployer en production

> [!WARNING]
> Le projet Supabase lié est la production. Il n'y a pas d'environnement intermédiaire.

## Application

Fusionner dans `main` suffit : GitHub Actions publie sur Azure Static Web Apps. Chaque PR a un aperçu.

## Base et Edge Functions

Aucun workflow ne les déploie. Si l'application dépend d'un changement de base ou de Function, le déployer **avant** la fusion, en restant compatible avec la version en ligne : la PWA peut garder une ancienne version en cache.

Lier le projet, une fois par poste :

```bash
supabase login
supabase link --project-ref goasmohjtsicgrncjzvf
```

Migrations, après relecture de la simulation :

```bash
supabase db push --dry-run
supabase db push
```

Edge Functions, une par une :

```bash
supabase functions deploy <nom>
```

> [!IMPORTANT]
> La vérification du JWT n'est pas déclarée dans `supabase/config.toml` : un déploiement l'active par défaut. `send-reminders` et `send-test-reminder` sont appelées avec `CRON_SECRET`, qui n'est pas un JWT : ajouter `--no-verify-jwt`. Pour les autres, relever le réglage actuel dans le dashboard avant de déployer.

Les secrets attendus sont listés dans la [référence de configuration](../reference/configuration.md).

## Scraper FFHB

Il s'exécute depuis `main` chaque jeudi. Pour le lancer tout de suite : workflow « Scraper FFHB » dans l'onglet Actions de GitHub.

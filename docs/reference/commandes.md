# Commandes et scripts

## Scripts

| Commande | Effet |
|---|---|
| `./scripts/rundev.sh` | Stack Supabase, Edge Functions et app sur la base locale |
| `./scripts/runprod.sh` | App locale sur la **base de production** |
| `dotnet run scripts/Screenshots.cs -- [options] [routes]` | Captures mobile et ordinateur, clair et sombre. Options : `--user`, `--url`, `--style`, `--out` |
| `dotnet run scripts/FloorGuard.cs [-- --base <ref>]` | Cherche dans le diff un recul du niveau de qualité |
| `dotnet run scripts/CoverageCheck.cs -- [--base <ref>] [--ratchet] <rapports>` | Seuils de couverture, sur des rapports Cobertura |
| `dotnet run scripts/OsvGate.cs -- <rapports json>` | Échoue sur une vulnérabilité high ou supérieure |
| `tests/scripts/send-test-reminder.sh <email> [match\|training] [rdvId]` | Envoie une notification de rappel réelle. Lit `SUPABASE_URL` et `CRON_SECRET` dans `.env` |

## Supabase

| Commande | Effet |
|---|---|
| `supabase start` / `supabase stop` | Démarre ou arrête la stack locale |
| `supabase status` | URL et clés locales |
| `supabase migration new <nom>` | Crée une migration |
| `supabase migration up` | Applique les migrations en attente en local |
| `supabase db reset` | Recrée la base locale : migrations puis seed |
| `supabase test db` | Tests pgTAP |

## Tests de mutation

```bash
dotnet tool restore
cd tests/HandballAsb.Scraper.Tests
dotnet dotnet-stryker
```

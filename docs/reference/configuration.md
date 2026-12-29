# Configuration, ports et secrets

## Ports locaux

| Port | Service |
|---|---|
| 5145 | App (HTTP) |
| 7142 | App (HTTPS) |
| 5179 | Serveur des tests Playwright |
| 54321 | API Supabase et Edge Functions |
| 54322 | Postgres |
| 54323 | Supabase Studio |
| 54324 | Boîte mail de test |

## Application

| Fichier | Utilisé par |
|---|---|
| `src/HandballAsb.Web/wwwroot/appsettings.Development.json` | `rundev.sh` (base locale) |
| `src/HandballAsb.Web/wwwroot/appsettings.json` | Production et `runprod.sh` |

Ces fichiers sont servis au navigateur : seules des clés publiques y ont leur place.

## Comptes locaux (seed)

| Rôle | Email |
|---|---|
| Joueur | `joueur01.local@yopmail.com` à `joueur25.local@yopmail.com` |
| Entraîneur | `entraineur.local@yopmail.com` |
| Admin | `admin.local@yopmail.com` |

## Secrets des Edge Functions

En local : `supabase/functions/.env`. En production : `supabase secrets set`. `SUPABASE_URL`, `SUPABASE_ANON_KEY` et `SUPABASE_SERVICE_ROLE_KEY` sont fournis par Supabase.

| Variable | Utilisée par |
|---|---|
| `VAPID_PUBLIC_KEY`, `VAPID_PRIVATE_KEY`, `VAPID_SUBJECT` | `notify-selection`, `send-reminders`, `send-test-reminder` |
| `CRON_SECRET` | `send-reminders`, `send-test-reminder` |
| `LOGIN_ALIASES`, `ADMIN_LOGIN_EMAIL` | `login` |
| `GITHUB_SCRAPER_DISPATCH_PAT` | `trigger-ffhb-scraper` |

Le job pg_cron lit aussi `send_reminders_url` et `cron_secret` dans le Vault de la base.

## GitHub Actions

| Nom | Type | Utilisé par |
|---|---|---|
| `SUPABASE_URL` | variable | Scraper FFHB |
| `SUPABASE_SERVICE_ROLE_KEY` | secret | Scraper FFHB |
| `AZURE_STATIC_WEB_APPS_API_TOKEN_GENTLE_WATER_0D928DE03` | secret | Déploiement |

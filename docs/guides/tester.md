# Lancer les tests et les contrôles

Le choix du niveau de test et les conventions sont dans [TESTING_GUIDELINES.md](../../TESTING_GUIDELINES.md).

## Ce que la CI vérifie

```bash
dotnet build HandballAsb.slnx
dotnet test tests/HandballAsb.Web.Tests/HandballAsb.Web.Tests.csproj
dotnet test tests/HandballAsb.Scraper.Tests/HandballAsb.Scraper.Tests.csproj
supabase test db
(cd supabase/functions && deno test)
dotnet run scripts/FloorGuard.cs
gitleaks detect --redact --no-banner
```

`supabase test db` demande une stack démarrée (`supabase start`).

## Tests de bout en bout (Playwright)

Ils ne tournent pas en CI. Ils démarrent leur propre serveur sur le port 5179 et installent Chromium, mais demandent la stack locale et ses Edge Functions :

```bash
supabase start
supabase functions serve --env-file supabase/functions/.env
```

Puis, dans un autre terminal :

```bash
dotnet test tests/HandballAsb.Web.PlaywrightTests/HandballAsb.Web.PlaywrightTests.csproj
```

Le fichier `supabase/functions/.env` est créé par un premier `./scripts/rundev.sh`.

## Contrôler un changement visuel

L'app lancée avec `./scripts/rundev.sh` :

```bash
dotnet run scripts/Screenshots.cs -- --style Arrondi login entrainements matchs
```

Les images arrivent dans `.tmp/screenshots`.

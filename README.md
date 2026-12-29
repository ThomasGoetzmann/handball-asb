# handball-asb

Gestion des présences aux entraînements et matchs du club de handball de Betschdorf.

![Entraînements (style Rectangulaire) et matchs (style Arrondi), en clair et en sombre](docs/images/apercu.png)

Blazor WebAssembly (.NET 11) · Supabase (Postgres, RLS, Edge Functions) · Azure Static Web Apps

## Démarrer

[Configurer son poste de développement](docs/guides/poste-de-developpement.md) (outils et première installation), puis :

```bash
./scripts/rundev.sh
```

L'app tourne sur http://localhost:5145, avec la base Supabase locale. Se connecter avec l'un de ces comptes, sans mot de passe :

| Rôle       | Email                          |
|------------|--------------------------------|
| Joueur     | `joueur01.local@yopmail.com`   |
| Entraîneur | `entraineur.local@yopmail.com` |
| Admin      | `admin.local@yopmail.com`      |

Les matchs de démo sont datés par rapport au dernier chargement. S'ils sont passés, `supabase db reset` les recrée (efface la base locale).

`./scripts/runprod.sh` lance l'app locale sur la **base de production**.

## Tester

```bash
dotnet test tests/HandballAsb.Web.Tests/HandballAsb.Web.Tests.csproj
dotnet test tests/HandballAsb.Scraper.Tests/HandballAsb.Scraper.Tests.csproj
supabase test db
(cd supabase/functions && deno test)
```

## Organisation

| Dossier                   | Contenu                               |
|---------------------------|---------------------------------------|
| `src/HandballAsb.Web`     | L'application                         |
| `src/HandballAsb.Scraper` | Import des matchs depuis la FFHB      |
| `supabase`                | Migrations, Edge Functions, seed, pgTAP |
| `scripts`                 | Lancement, captures, contrôles qualité |

## Exploiter

- **Application** : déployée par GitHub Actions à chaque push sur `main`, avec un aperçu par PR.
- **Base et Edge Functions** : aucun workflow ne les déploie. Le faire à la main (`supabase db push`, `supabase functions deploy`).
- **Scraper FFHB** : chaque jeudi à 5 h UTC, ou à la demande (workflow « Scraper FFHB »).
- **Premier admin ou accès perdu** : [runbook](docs/runbooks/premier-admin.md).

## Documentation

La [documentation](docs/README.md) suit [Diátaxis](https://diataxis.fr/) :

| Besoin | Point d'entrée |
|---|---|
| Apprendre | [Premiers pas](docs/tutoriels/premiers-pas.md) |
| Accomplir une tâche | [Poste de développement](docs/guides/poste-de-developpement.md), [tester](docs/guides/tester.md), [modifier la base](docs/guides/modifier-la-base.md), [déployer](docs/guides/deployer.md) |
| Vérifier un fait | [Commandes](docs/reference/commandes.md), [configuration](docs/reference/configuration.md), [vocabulaire](CONTEXT.md) |
| Comprendre | [Architecture](docs/explication/architecture.md), [décisions](docs/adr) |

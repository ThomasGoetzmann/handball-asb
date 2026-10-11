# Constraints

Dernière revue : 2026-10-11 par @thomas

Niveau de qualité du projet, avec des seuils chiffrés. Chaque règle nomme la commande qui produit le verdict. Une règle sans commande n'est pas une contrainte.

Ce fichier ne s'affaiblit pas pour faire passer un changement : on corrige le code, ou on déclare une exception (tableau « Exceptions »).

## Socle (toujours appliqué, **bloque**)

Portée : le diff uniquement (lignes ajoutées ou supprimées par un changement). L'existant n'est pas concerné rétroactivement.

- Pas de nouvelle suppression d'analyseur : `#pragma warning disable`, `[SuppressMessage]`, `[ExcludeFromCodeCoverage]`, `deno-lint-ignore`, `@ts-ignore`, `nosemgrep`, `gitleaks:allow`
- Pas de stub non implémenté : `throw new NotImplementedException()`, `catch { }` vide
- Pas de test sauté ou supprimé sans raison dans le message de commit : `Skip =`, `Assert.Skip`, test ou fichier de test supprimé, assertion retirée d'un test conservé
- Pas de secret dans le code source
- Pas de seuil ni de règle de ce fichier affaibli pour faire passer un changement

### Limites du garde du socle

`scripts/FloorGuard.cs` lit le diff avec des motifs, il n'analyse pas le code : il attrape les raccourcis courants, pas une dissimulation volontaire.

- Il compare les lignes ajoutées et retirées depuis le merge-base avec `origin/main`, fichiers non suivis compris. Les commits non poussés comptent.
- Un `catch` vide n'est vu que s'il tient sur une ligne.
- Tests et assertions sont comptés **au net, par langage**, sur tout le diff : un test déplacé (migration Playwright vers bUnit) ne compte pas comme perdu. Supprimer une fonctionnalité avec ses tests est signalé : c'est voulu, la validation se fait à la main (voir `TESTING_GUIDELINES.md`).
- Il ne lit pas les messages de commit : « sans raison dans le message » se juge en revue.
- Un `<NoWarn>` ajouté est un silence d'analyseur, donc une exception à tracer ici.
- Un resserrement (seuil relevé, `avertit` devenu `bloque`) reste silencieux, un relâchement est bruyant.
- Code de sortie `2` : le garde n'a pas pu s'exécuter (pas de merge-base, clone superficiel). En CI, il faut `fetch-depth: 0`.

## Règles chiffrées

| Dimension | Règle | Vérifié par | Quand | Mode | Statut |
|-----------|-------|-------------|-------|------|--------|
| Socle | Aucune violation du socle ci-dessus, sur le diff depuis `origin/main` | `dotnet run scripts/FloorGuard.cs` (sous-dossier : `dotnet run --file`) | fin de tâche, CI | bloque | actif dans le hook Stop et la CI |
| Types / lint | Zéro avertissement ni erreur (`TreatWarningsAsErrors`, règles `.editorconfig`) | `dotnet build HandballAsb.slnx` | fin de tâche, CI | bloque | actif |
| Tests | Tous les tests unitaires, pgTAP et Deno passent | `.claude/hooks/StopChecks.cs`, `.github/workflows/build-and-test.yml` | fin de tâche, CI | bloque | actif |
| Secrets | Aucun secret dans l'historique git (config : `.gitleaks.toml`, exception E1) | `gitleaks detect --redact --no-banner` | fin de tâche, CI | bloque | actif dans le hook Stop et la CI |
| Sécurité : dépendances | Rien de niveau high ou supérieur (CVSS ≥ 7.0) | `osv-scanner scan source` sur les `.csproj` et les `deps.json` du build, puis `dotnet run scripts/OsvGate.cs` | CI | bloque | actif en CI (osv-scanner n'est pas installé en local) |
| Couverture : lignes modifiées | ≥ 80 % des lignes modifiées couvertes (seuil par défaut : assez haut pour forcer un test, assez bas pour une ligne de configuration) | `dotnet run scripts/CoverageCheck.cs -- <rapports cobertura>` (rapports produits par `dotnet test <projet> -- --coverage --coverage-output-format cobertura`), croisé avec `git diff` | fin de tâche, CI | **avertit toujours** | actif dans le hook Stop et la CI |
| Architecture | Zéro violation des 3 règles ci-dessous | `dotnet test tests/HandballAsb.Web.Tests/HandballAsb.Web.Tests.csproj -- --filter-trait "Category=Architecture"` | fin de tâche, CI | avertit jusqu'au **2026-10-25**, bloque ensuite | actif dans le hook Stop et la CI (avertit puis bloque à l'échéance, lue dans ce fichier) |
| Durée | Ensemble des vérifications de fin de tâche ≤ 90 s (plafond, pas cible). Une vérification qui dépasse passe en CI, on ne relève pas le plafond | `time dotnet run .claude/hooks/StopChecks.cs` | fin de tâche | avertit | actif (hook complet mesuré à 10 s sur 90 s) |

Au moins une contrainte est externe (que l'agent ne peut pas satisfaire en écrivant du code qui ne fonctionne pas) : gitleaks et osv-scanner.

Les dépendances des Edge Functions (Deno) ne sont pas analysées : le dépôt n'a pas de `deno.lock` pour osv-scanner.

### Règles d'architecture

Écrites dans `tests/HandballAsb.Web.Tests/Architecture/ArchitectureTests.cs`. Un `NotEmpty` empêche une règle de passer à vide, et le test de Models calcule la liste des autres dossiers : un nouveau dossier est couvert sans modifier le test.

- **R1** : `Pages`, `Components` et `Layout` n'utilisent pas Supabase ni Postgrest directement, ils passent par un service.
- **R2** : aucun type hors de `Pages` ne dépend de `Pages`. Seule exception de principe : `App`, la racine du routeur, qui référence la page `NotFound`.
- **R3** : `Models` ne dépend d'aucun autre dossier de `HandballAsb.Web`.

Constaté le 2026-10-11, hors règles : deux cycles de dépendances entre dossiers (`Matches` ↔ `Selection`, `Device` ↔ `Theme`). Une règle « pas de cycle » a été écartée pour l'instant.

## Mesuré, pas encore appliqué (cliquets)

On enregistre l'état actuel et on interdit de le dégrader, avec une tolérance de 0.5 point. Quand une valeur s'améliore, on met la ligne à jour ; quand elle baisse, c'est un constat à traiter.

Mesuré le 2026-10-11, rapport cobertura, lignes, **en configuration Debug** (celle du hook et de la CI : en Release, l'optimiseur réduit les lignes mesurables et donne d'autres taux, 35.9 % pour Web et 70.7 % pour Scraper) :

| Métrique | Aujourd'hui | Plancher | Direction |
|----------|-------------|----------|-----------|
| Couverture `HandballAsb.Web` | 34.5 % (1 682 / 4 878) | ≥ 34.0 % | ne doit pas baisser |
| Couverture `HandballAsb.Scraper` | 72.8 % (367 / 504) | ≥ 72.3 % | ne doit pas baisser |

Le chiffre Web est bas parce que `Pages/` (14.9 %) et `Components/` (15.4 %) sont surtout exercés par les tests Playwright, que ni la CI ni cette mesure ne comptent. C'est un repère de non-régression, pas une évaluation de la protection réelle.

Les cliquets avertissent comme le reste de la couverture.

## Exceptions

| ID | Règle | Chemin | Raison | Responsable | Expire |
|----|-------|--------|--------|-------------|--------|
| E1 | Secrets (gitleaks) | 3 valeurs exactes, chacune dans son seul fichier (`.gitleaks.toml`) : `appsettings.json` et `appsettings.Development.json` (wwwroot), `tests/HandballAsb.Web.Tests/Ui/ComponentTestContext.cs` | Clés Supabase anon/publishable : publiques par conception dans une app Blazor WASM (la sécurité repose sur la RLS). Rôle `anon` vérifié, aucun `service_role`. Une autre valeur dans ces mêmes fichiers reste détectée. Les `.env` locaux sont ignorés par git | @thomas | 2027-10-11 |

Une exception a un responsable et une date d'expiration (90 jours par défaut, jamais plus d'un an).

# Règles de test

Vient en complément de [CODING_GUIDELINES.md](./CODING_GUIDELINES.md), qui s'applique aussi au code de test.

## Piles de test

| Pile | Ce qu'elle teste | Emplacement | Commande | CI |
|---|---|---|---|---|
| xUnit v3 | Logique C# (services, mapping, parsing) | `tests/HandballAsb.Web.Tests`, `tests/HandballAsb.Scraper.Tests` | `dotnet test <csproj>` | oui |
| bUnit (sur xUnit v3) | Rendu et interactions d'un composant Blazor, sans navigateur ni backend | `tests/HandballAsb.Web.Tests/Ui` | `dotnet test <csproj>` | oui |
| Deno | Handlers des Edge Functions, avec dépendances injectées (`createHandler(deps)`) | `supabase/functions/*/*.test.ts` | `deno test` dans `supabase/functions` | oui |
| pgTAP | Schéma, RPC, RLS/RBAC | `supabase/tests/*_test.sql` | `supabase test db` (stack locale démarrée) | oui |
| Playwright | Parcours d'écran de bout en bout | `tests/HandballAsb.Web.PlaywrightTests` | `dotnet test <csproj>` | **non** |

- Tester au niveau le plus bas qui couvre le comportement.
- Une règle d'accès (RLS, permission) se teste en pgTAP, pas seulement dans l'UI.
- Playwright ne tourne pas en CI : un comportement critique ne doit pas reposer uniquement sur un test Playwright.
- Ce qui se voit dans un composant (visibilité selon le rôle, validation, préférences) se teste en bUnit.
  Playwright reste pour ce qui traverse le backend : persistance, rechargement complet, Edge Functions, contraintes Postgres.
- bUnit : hériter de `ComponentTestContext`, qui fournit des doubles pour la session (`IAuthSession`), les Permissions, le Profil (`IProfileStore`) et le stockage de l'appareil.
  Une page qui charge ses données via un service adossé à Supabase n'est pas testable ainsi tant que ce service n'a pas de seam.

## Tests de mutation (Stryker.NET)

Complète la couverture : elle dit quelles lignes sont exécutées, Stryker dit si les tests détectent un changement de comportement. Mesure ponctuelle, hors CI et hors hook Stop.

```
dotnet tool restore
cd tests/HandballAsb.Scraper.Tests
dotnet dotnet-stryker
```

- Configuré pour `HandballAsb.Scraper` (`stryker-config.json`). Le projet de tests utilise Microsoft Testing Platform, d'où `test-runner: mtp` (en preview côté Stryker).
- Rapport HTML dans `StrykerOutput/` (ignoré par git).
- Un mutant survivant n'est pas forcément un test manquant : les messages de log et les mutants équivalents sont du bruit.

## Nommage

- Le nom d'un test est une phrase en français qui décrit le comportement attendu, pas l'implémentation.
  C'est une exception assumée à la règle « identifiants en anglais » : un nom de test est de la documentation métier.
- C# : PascalCase sans accents (ex. `RenvoieNullQuandLeMotifEstLeDefaut`).
  Un `_` peut séparer le scénario du résultat (ex. `UneSeuleEquipeCoachable_CibleCetteEquipeMemeSansSelection`).
- Deno : la phrase complète dans `Deno.test("…")`.
- pgTAP : la phrase dans la description de chaque assertion.
- Les tests existants qui suivent une autre convention ne sont pas renommés.
  Dans un fichier existant, garder la convention du fichier.

## Structure

- Dans l'idéal, toujours faire apparaître `// Arrange`, `// Act`, `// Assert` dans un test (C# et Deno).
- pgTAP : l'action et l'assertion tiennent souvent dans une même requête ; regrouper le jeu de données en tête du fichier.

## Assertions

- S'assurer qu'il y a un seul `Assert` par test unitaire.
- Si plusieurs assertions sont nécessaires, utiliser `Assert.Multiple` (xUnit v3) plutôt que plusieurs `Assert` à la suite : un seul échec rapporté ne masque pas les autres.
- `Assert.Multiple` est synchrone (`params Action[]`) : pour un test asynchrone (ex. Playwright), regrouper les vérifications liées dans une seule méthode d'assertion nommée (ex. `AssertRosterAsync`) plutôt que d'enchaîner plusieurs `Assertions.Expect` — l'équivalent d'un seul `Assert` du point de vue du test appelant.

## Tests de régression

- Tout bug corrigé s'accompagne d'un test qui échoue sans le correctif.
- Un commentaire court cite le bug ou l'issue (ex. `// Régression #155 : …`).
- Si le bug n'est testable qu'en Playwright, le signaler à l'utilisateur : ce test ne tournera pas en CI.

## Modification d'un test existant

- Adapter un test existant pour suivre un refactoring (renommage, changement de signature, déplacement de code) est autorisé sans validation préalable.
- En dehors d'un refactoring, ne jamais supprimer ou modifier un test existant sans une des deux justifications suivantes :
  1. **La nouvelle fonctionnalité demandée nécessite explicitement ce changement** (ex. le comportement testé change volontairement) → prévenir l'utilisateur du changement et de sa raison, sans attendre son accord pour continuer.
  2. **Le test n'a plus lieu d'être, ou contredit ce qui est demandé** → demander confirmation à l'utilisateur *avant* de supprimer ou modifier le test.
- Dans le doute sur la catégorie (refactoring vs. changement de comportement), traiter comme le cas 2 et demander confirmation.

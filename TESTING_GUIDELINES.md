# Règles de test

Vient en complément de [CODING_GUIDELINES.md](./CODING_GUIDELINES.md), qui s'applique aussi au code de test.

## Structure

- Dans l'idéal, toujours faire apparaître `// Arrange`, `// Act`, `// Assert` dans un test.

## Assertions

- S'assurer qu'il y a un seul `Assert` par test unitaire.
- Si plusieurs assertions sont nécessaires, utiliser `Assert.Multiple` (xUnit v3) plutôt que plusieurs `Assert` à la suite : un seul échec rapporté ne masque pas les autres.
- `Assert.Multiple` est synchrone (`params Action[]`) : pour un test asynchrone (ex. Playwright), regrouper les vérifications liées dans une seule méthode d'assertion nommée (ex. `AssertRosterAsync`) plutôt que d'enchaîner plusieurs `Assertions.Expect` — l'équivalent d'un seul `Assert` du point de vue du test appelant.

## Modification d'un test existant

- Adapter un test existant pour suivre un refactoring (renommage, changement de signature, déplacement de code) est autorisé sans validation préalable.
- En dehors d'un refactoring, ne jamais supprimer ou modifier un test existant sans une des deux justifications suivantes :
  1. **La nouvelle fonctionnalité demandée nécessite explicitement ce changement** (ex. le comportement testé change volontairement) → prévenir l'utilisateur du changement et de sa raison, sans attendre son accord pour continuer.
  2. **Le test n'a plus lieu d'être, ou contredit ce qui est demandé** → demander confirmation à l'utilisateur *avant* de supprimer ou modifier le test.
- Dans le doute sur la catégorie (refactoring vs. changement de comportement), traiter comme le cas 2 et demander confirmation.

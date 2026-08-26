# Règles de test

Vient en complément de [CODING_GUIDELINES.md](./CODING_GUIDELINES.md), qui s'applique aussi au code de test.

## Structure

- Dans l'idéal, toujours faire apparaître `// Arrange`, `// Act`, `// Assert` dans un test.

## Assertions

- S'assurer qu'il y a un seul `Assert` par test unitaire.
- Si plusieurs assertions sont nécessaires, utiliser `Assert.Multiple` (xUnit v3) plutôt que plusieurs `Assert` à la suite : un seul échec rapporté ne masque pas les autres.
- `Assert.Multiple` est synchrone (`params Action[]`) : pour un test asynchrone (ex. Playwright), regrouper les vérifications liées dans une seule méthode d'assertion nommée (ex. `AssertRosterAsync`) plutôt que d'enchaîner plusieurs `Assertions.Expect` — l'équivalent d'un seul `Assert` du point de vue du test appelant.

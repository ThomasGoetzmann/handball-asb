# Premiers pas : de la base locale au premier changement

À la fin, vous aurez lancé l'application, joué deux rôles et modifié un écran.

Prérequis : un [poste de développement configuré](../guides/poste-de-developpement.md).

## 1. Lancer

```bash
./scripts/rundev.sh
```

Ouvrez http://localhost:5145.

## 2. Répondre en tant que Joueur

Connectez-vous avec `joueur01.local@yopmail.com`. Sur un entraînement à venir, répondez **Présent**.

## 3. Voir la réponse en tant qu'Entraîneur

Dans une fenêtre privée, connectez-vous avec `entraineur.local@yopmail.com`. Ouvrez le même entraînement : le joueur figure parmi les présents.

## 4. Retrouver la donnée

Ouvrez Studio (http://127.0.0.1:54323), table `response`. La ligne créée à l'étape 2 porte la valeur `present`.

## 5. Modifier un écran

Ouvrez `src/HandballAsb.Web/Pages/About.razor` et changez un texte visible. Arrêtez le script avec `Ctrl+C`, relancez-le, puis affichez la page À propos.

## 6. Vérifier

```bash
dotnet test tests/HandballAsb.Web.Tests/HandballAsb.Web.Tests.csproj
```

Annulez ensuite votre essai :

```bash
git restore src/HandballAsb.Web/Pages/About.razor
```

## Ensuite

- Comprendre ce que vous venez de parcourir : [architecture](../explication/architecture.md).
- Ajouter une donnée : [modifier la base](../guides/modifier-la-base.md).

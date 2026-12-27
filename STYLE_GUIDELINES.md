# Style guidelines

Repères pour modifier l'apparence de l'app. Les décisions de design (palette, typographie, rayons) sont dans [docs/charte-graphique.md](./docs/charte-graphique.md).

## Feuilles de style

- Dossier : `src/HandballAsb.Web/wwwroot/css/`. `theme*.css` pose les tokens (couleurs, rayons, ombres), `app*.css` la disposition.
- Rectangulaire (`theme.css`, `app.css`) et Arrondi (`*-arrondi.css`) sont complets et indépendants : une évolution commune se reporte dans les deux.
- Noël (`*-noel.css`) importe Arrondi et n'ajoute que l'habillage.
- Nouvel An (`*-nouvelan.css`) importe aussi Arrondi ; ses décors animés sont dans `wwwroot/js/nouvelan.js`, démarré et retiré par `setNouvelAn`.
- Le style est appliqué par `applyAppStyle` dans `index.html`, et choisi dans Préférences (`StylePreference`).
- Ne pas lire `app-arrondi.css`, `app.css` ou `app-noel.css` en entier (1 400 à 2 400 lignes, SVG encodés dans Noël) : chercher le sélecteur, puis lire la plage utile.

## Balisage

- En-tête, menu ⚙ et tab-bar : `Layout/AppLayout.razor`.
- Cartes : `Components/Trainings/TrainingCard.razor` et `Components/Matches/MatchCard.razor`. Pour un changement visuel, s'arrêter à `@code`.
- `.header-divider` est un div vide : point d'accroche pour un décor d'en-tête.

## Pièges

- Un décor en `z-index` négatif disparaît si `html` a un fond : le poser sur `body` seulement.
- Le thème Auto n'a pas d'attribut `data-theme` : une valeur sombre s'écrit sous `[data-theme="dark"]` et dans `@media (prefers-color-scheme: dark)`.
- Vert et rouge sont réservés à Présent et Absent : ne pas en faire une couleur d'accent.
- Un décor ne capte pas le clic (`pointer-events: none`) et s'arrête avec `prefers-reduced-motion`.

## Vérifier

Lancer l'app avec `./scripts/rundev.sh`, puis prendre les captures (mobile et ordinateur, clair et sombre) :

```bash
dotnet run scripts/Screenshots.cs -- --style Arrondi login entrainements matchs calendrier preferences
```

- Les images arrivent dans `.tmp/screenshots` (ignoré par git).
- Le script bloque tout appel vers un serveur distant : il échoue si l'app tourne avec `runprod.sh`.
- `--user` change de compte. Comptes locaux, sans mot de passe : `joueur01.local@yopmail.com` (Joueur, par défaut), `entraineur.local@yopmail.com` (Entraîneur), `admin.local@yopmail.com` (Admin).

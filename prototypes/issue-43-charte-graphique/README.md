# Prototype — Charte graphique (issue #43)

Prototype **jetable**, ne pas fusionner tel quel dans une implémentation finale (voir `.claude/plugins/.../prototype/UI.md`, anti-patterns).

## Point de départ

Deux visuels Instagram A.S Betschdorf (section handball) apportés par Thomas. Couleur de marque mesurée précisément dessus (identique sur fond clair et fond sombre) : orange **#ED5A0C** (échantillonné entre `#F35912` et `#ED5602` selon les zones), associé à du noir quasi pur et du blanc, typographie très grasse en majuscules, ton énergique (éclaboussures, coups de pinceau).

## Ce que montre ce prototype

Les tokens proposés appliqués aux vrais composants de l'app (classes reprises telles quelles de `src/HandballAsb.Web/wwwroot/css/app.css` : `.card`, `.breakdown`, `.btn-present/.btn-absent`, `.tab-bar`, `.topline`, `.settings-gear`...) plutôt que sur des pastilles abstraites — thème clair et sombre, plus un sélecteur de police pour comparer 3 candidats sur les titres réels.

## Décisions prises avec Thomas

- **`--accent` devient l'orange de marque** (`#ee5a0c` clair / `#ff6a1a` sombre), remplaçant le vert qu'il partageait auparavant avec `--present-text` — les deux rôles sont maintenant clairement dissociés.
- **Rouge/vert/gris redérivés** (plus saturés, plus francs) pour matcher l'énergie de la marque au lieu du pastel d'origine, en gardant le rouge sur une teinte crimson nettement différente de l'orange (jamais de confusion visuelle avec l'accent).
- **Gris neutres réchauffés** (`--bg`, `--line`, `--muted`) : gris froid → gris légèrement chaud, cohérent avec le fond crème des visuels.
- **Thème sombre** : entièrement nouveau (l'app n'en a pas aujourd'hui), mêmes rôles de tokens, valeurs adaptées pour rester lisibles sur fond quasi noir.
- **Iconographie** : passage des emojis/glyphes unicode (⚙ ✏️ ✕ 📍) à Bootstrap Icons (SVG, CDN `cdn.jsdelivr.net/npm/bootstrap-icons`) — décidé avec Thomas, à réintégrer en dépendance réelle dans l'implémentation (#44).

## Question encore ouverte (non tranchée par ce prototype)

**Police d'accroche pour les titres** (`.brand-title`, `.section-heading` uniquement — jamais le corps de texte, pour rester lisible). Trois candidats chargés depuis Google Fonts, à comparer via le sélecteur en haut de page (`data-font` sur `<body>`, cycle au clic) :

- `system` — police système actuelle, juste en graisse 900 (aucune dépendance)
- `anton` — très condensée, impact maximal, la plus proche du ton "poster" des visuels
- `archivo` — Archivo Black, bloc gras, un peu moins condensée qu'Anton
- `poppins` — Poppins 900, plus ronde/amicale, la moins "poster"

Pas de recommandation tranchée : question de goût, à choisir avec Thomas en ouvrant le prototype.

## Lancer

Ouvrir `index.html` directement dans un navigateur (double-clic) — fichier HTML/CSS/JS autonome, sans dépendance locale (charge Google Fonts et Bootstrap Icons depuis leurs CDN respectifs, connexion internet nécessaire pour voir les polices/icônes).

- Bouton **Thème** (haut droite) : bascule clair/sombre.
- Bouton **Système / Anton / Archivo Black / Poppins 900** (haut droite) : cycle les 4 candidats de police sur les titres.
- Nuancier en bas de page : chaque token, valeur actuelle de `theme.css` (barrée) à côté de la valeur proposée, pour le thème actif.

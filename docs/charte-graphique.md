# Charte graphique v1

Décidée dans [Extraire une charte graphique à partir de visuels de référence](https://github.com/ThomasGoetzmann/handball-asb/issues/43), à partir de deux visuels Instagram A.S Betschdorf (section handball) apportés par Thomas. Document de référence pour [Mettre en place le thème (charte graphique) et adapter l'UX](https://github.com/ThomasGoetzmann/handball-asb/issues/44) et [Thème clair / thème sombre : bascule utilisateur](https://github.com/ThomasGoetzmann/handball-asb/issues/45) — ce n'est pas un nouveau round de décision, seulement l'assemblage de ce qui a été tranché.

Source de vérité exécutable des couleurs/rayons : [`theme.css`](../src/HandballAsb.Web/wwwroot/css/theme.css). Ce document explique le *pourquoi* de chaque token et les règles d'usage à respecter en les câblant sur les composants — il ne redéfinit pas les valeurs, il les documente.

Prototype de référence (jetable, pas dans `main`) : branche [`prototype/issue-43-charte-graphique`](https://github.com/ThomasGoetzmann/handball-asb/tree/prototype/issue-43-charte-graphique), fichier `prototypes/issue-43-charte-graphique/index.html` — ouvrir directement dans un navigateur pour voir la charte appliquée aux vrais composants (Carte Match, badges, tab-bar), clair et sombre.

## Direction

Identité du club mesurée sur les visuels de référence : orange vif (~`#ED5A0C`, identique sur fond clair et fond sombre) + noir quasi pur + blanc, typographie très grasse en majuscules, ton énergique (éclaboussures, coups de pinceau). La charte en retient l'esprit — couleur d'accent forte, contrastes francs, cadres nets — sans chercher à reproduire la texture "poster" (éclaboussures, dégradés) dans une interface utilitaire dense.

## Palette

### Accent

`--accent` (`#ee5a0c` clair / `#ff6a1a` sombre) : LA couleur de marque. `--accent-hover` pour les états actifs/pressés des éléments interactifs en accent.

**Usages décidés** (à respecter pour rester cohérent en étendant l'UI plus tard) :
- Nom du club adverse sur une Carte Match (voir [Disposition de carte](#disposition-de-carte-match--entraînement))
- Pastille de compétition (SM1/SM2)
- Icône Domicile/Extérieur, **uniquement** quand le Match est à l'extérieur (déplacement) — l'icône Domicile reste en `--ink`
- Icône + liseré de l'onglet actif (tab-bar ; en style Arrondi, pastille teintée)
- Boutons d'action primaires (ex. connexion, « + Créer », « + Inscrire »)
- Style Arrondi uniquement : liseré gauche d'une carte Weekend (Calendrier), anneau de focus clavier, option active d'une liste de Préférences, ligne sélectionnée de la Sélection de Match (fond teinté)
- Bouton ← Retour d'un panneau plein écran (style Rectangulaire ; en style Arrondi, pastille fantôme `--ink`, `--accent` au survol)

**Non-usages** : jamais pour "Présent"/"Absent" (restent vert/rouge sémantiques), ni pour le libellé "Domicile"/"Extérieur" lui-même (reste `--ink` en gras — seule son icône change de couleur).

### Neutres

`--ink` (texte principal), `--muted` (texte secondaire), `--line` (bordures légères), `--bg` (fond de page), `--surface` (fond des cartes/barres, distinct de `--bg`).

Resserrés volontairement par rapport à un gris "de base" : `--ink` se rapproche du noir quasi pur mesuré sur les visuels (`#080707`) plutôt qu'un noir adouci, et `--muted` gagne un contraste sensiblement plus élevé (~5:1 → ~8,8:1 en clair) pour rester net à côté de l'accent — cohérent avec le ton "tranché" du poster plutôt qu'un rendu pastel.

### Statuts (Présent / Absent / Sans réponse)

Deux familles de tokens à ne pas confondre :

- **`--present-text` / `--absent-text` / `--unknown-text`** — texte sur fond clair/`--surface` (résumé replié "x présents, y absents", "Répondu : Présent"). Changent entre thème clair et sombre.
- **`--present` / `--absent` / `--unknown`** (fond) + **`--on-present` / `--on-absent`** (texte dessus) — remplissage plein des badges (breakdown déplié) et des boutons Présent/Absent. **Indépendants du thème** : un badge plein doit rester identique quel que soit le thème actif. Le texte dessus (`--on-present`/`--on-absent`) est du blanc pur, pas `--present-text`/`--absent-text` — ces derniers n'ont pas assez de contraste une fois posés sur un fond plein saturé plutôt que sur `--surface`.

**Palette retenue : Basilic/Groseille** (`--present: #157d12`, `--absent: #c8193c`). Choisie après comparaison de 7 nuances au total :

| Nuance | Verdict |
|---|---|
| **Basilic/Groseille** | **Retenue.** |
| Forêt/Cerise | Bonne alternative, proche de Basilic/Groseille. |
| Émeraude/Framboise | Correcte mais moins compatible avec l'orange de marque (vert trop teal). |
| Olivier/Grenat, Trèfle/Rubis, Sapin/Grenadine, Menthe/Fraise | Écartées, moins convaincantes que Basilic/Groseille à l'usage. |
| Olive/Bordeaux | Écartée — trop terne. |
| Kelly/Corail | Écartée — trop clair (nécessitait un texte noir pour rester lisible, cf. `--on-present` ci-dessus). |

Méthode utilisée pour dériver les 5 nuances "Olivier" à "Menthe" : même saturation/luminosité au sein de chaque famille (vert : S75% L28% ; rouge : S78% L44%), seule la teinte varie — pour comparer des nuances à "poids visuel" égal plutôt que des essais disparates. Si la palette doit être réajustée un jour, partir de cette méthode plutôt que de choisir une couleur au hasard.

## Typographie

- **Titres** (en-tête de l'app, intitulés de section) : **Chivo 900** (Google Fonts), en majuscules. Préféré à 6 autres candidats testés (Anton, Archivo Black, Poppins, Rubik, Montserrat + la police système en 900) pour son équilibre bloc-gras/lisible.
- **Corps de texte** : police système (`-apple-system, "Segoe UI", Roboto, Helvetica, Arial, sans-serif`), inchangée — décision explicite de ne pas charger de police custom pour le texte courant (lisibilité éprouvée à petite taille sur mobile, zéro latence de chargement).
- **Nom du club adverse** (voir [Disposition de carte](#disposition-de-carte-match--entraînement)) : **police système, pas Chivo 900** — testé, le rendu était trop imposant à la taille d'un sous-titre de carte. Il se distingue par sa couleur (`--accent`) et son gras, pas par une police différente.

## Iconographie

[Bootstrap Icons](https://icons.getbootstrap.com/) (SVG), en remplacement des emojis/glyphes unicode actuellement en dur dans les composants (`⚙ ✏️ ✕ 📍 › v`). Mapping à appliquer en #44 :

| Usage | Avant | Après |
|---|---|---|
| Réglages | `⚙` | `bi-gear-fill` |
| Modifier une réponse | `✏️` | `bi-pencil` |
| Annuler une réponse | `✕` | `bi-x-lg` |
| Lieu | `📍` | `bi-geo-alt-fill` |
| Déplier une carte | `v` | `bi-caret-down-fill` |
| Replier une carte | `^` | `bi-caret-up-fill` |
| Se déconnecter | — | `bi-box-arrow-right` |
| Onglet Entraînement | — | `bi-stopwatch` |
| Onglet Match | — | `bi-trophy` |
| Date | — | `bi-calendar3` |
| Heure | — | `bi-clock` |
| Domicile | — | `bi-house-door-fill` |
| Extérieur | — | `bi-signpost-split-fill` |

## Ton général

> Toujours en vigueur pour le style Rectangulaire (par défaut). Le style Arrondi utilise d'autres rayons, voir [refonte UI moderne](#refonte-ui-moderne-v2).

- **Cadres légèrement arrondis** (`--radius`, 3px) : cartes, badges, boutons, chevron, icône réglages — nettement moins arrondi que le scaffold initial (16px/10px/6-8px), mais pas des angles droits pour autant (testé, jugé trop dur).
- **Pastilles rondes** (`--radius-pill`, 8px) : réservé à la pastille de compétition (SM1/SM2) et à toute future puce de statut ronde — reste sensiblement plus arrondie que le reste, comme dans le scaffold initial.

## Disposition de carte Match / Entraînement

Pas une décision de charte graphique au sens strict, mais actée pendant ce ticket en réagissant au rendu réel — à respecter en #44 :

1. Nom du club adverse (police système, `--accent`, gras) — tout en haut.
2. Domicile / Extérieur, sur sa propre ligne, avec icône (voir [Iconographie](#iconographie)).
3. Date, sur sa propre ligne, avec icône.
4. Heure, sur sa propre ligne, avec icône à la **même taille** que celle de la date (les deux lignes n'ont pas la même taille de texte, l'icône reste identique).
5. Lieu (inchangé).

**Note technique pour #44** : `FormatWhen()` (`MatchCard.razor`/`TrainingCard.razor`) construit aujourd'hui une seule chaîne "jour date, heure" — à scinder en deux méthodes/propriétés (date, heure) pour alimenter les deux lignes séparées.

## Contraste des cartes (#66)

> Toujours en vigueur pour le style Rectangulaire (par défaut). Le style Arrondi utilise un liseré translucide et une ombre douce, voir [refonte UI moderne](#refonte-ui-moderne-v2).

Une fois la charte en usage réel, le contraste carte/fond restait trop faible (carte qui se fond dans le fond, clair comme sombre) — retravaillé dans [Contraste : cartes Match/Entraînement vs fond (blanc/noir)](https://github.com/ThomasGoetzmann/handball-asb/issues/66) à partir d'un prototype comparant plusieurs teintes de gris et styles de bordure/ombre (branche [`prototype/issue-66-contraste-cartes`](https://github.com/ThomasGoetzmann/handball-asb/tree/prototype/issue-66-contraste-cartes), fichiers `index.html` et `index-sombre.html`).

**Décision retenue**, portée par de nouveaux tokens `--card-border`/`--card-shadow` (theme.css) — le traitement qui détache le mieux la carte du fond diffère entre les deux thèmes :

- **Clair** : `--bg` resserré vers un gris neutre (`#ebebeb`, contre `#faf8f6` avant) pour agrandir l'écart avec la carte blanche (`--surface` inchangé). Bordure inchangée (1.5px `--ink`), pas d'ombre.
- **Sombre** : `--surface` éclairci (`#2a2a2a`, contre `#1c1a18` avant) pour se détacher d'un `--bg` resté quasi noir, combiné à une bordure `--accent` (2px, au lieu de `--ink`) + une ombre portée — la bordure `--ink` seule restait peu lisible sur un fond déjà très sombre.

Une piste beige plus chaude (`#ece3d6` en clair) a été écartée en cours de route, jugée trop tirée vers le rouge/orange — préférence donnée à un gris neutre (R≈G≈B).

`--bg`/`--surface` étant des tokens partagés (pas propres à `.card`), ce changement se répercute aussi sur la tab-bar et les menus déroulants (assombris/éclaircis en cohérence avec le reste de l'UI) — pas seulement sur les cartes Match/Entraînement.

## Notes pour le câblage (#44)

- `theme.css` définit déjà tous les tokens ci-dessus (clair + sombre, voir son en-tête) ; ce ticket ne les a pas câblés sur les composants, seulement posés.
- `app.css` contient encore des couleurs neutres en dur héritées du scaffold (`#fff`, `#fafafa`, `#999`, `#f2f2f2`) à remplacer par `--surface`/`--line`/`--bg` où pertinent, et des rayons en dur (16px/10px/6-8px) à remplacer par `var(--radius)`/`var(--radius-pill)`.
- Ne pas réintroduire une confusion entre `--accent` et `--present-text` : avant ce ticket, les deux tokens portaient la même valeur (vert) dans le scaffold initial — ce n'est plus le cas, `--accent` est maintenant l'orange de marque.

## Refonte UI moderne (v2)

**Style optionnel « Arrondi »**, à choisir dans Préférences > Style ; le style d'origine reste le style par défaut sous le nom « Rectangulaire ». Les deux sont des paires de feuilles complètes et indépendantes (`theme.css`/`app.css` pour Rectangulaire, `theme-arrondi.css`/`app-arrondi.css` pour Arrondi), basculées par `applyAppStyle` (index.html) : une évolution qui doit toucher les deux styles se reporte dans les deux fichiers.

Garde l'identité v1 (orange `--accent`, noir quasi pur, Chivo 900 en titres, police système pour le texte, Bootstrap Icons, palette Basilic/Groseille) et modernise la forme. 
### Nouveaux tokens (`theme.css`)

| Token | Rôle |
|---|---|
| `--radius-lg` (14px) | Cartes, panneaux, tableaux, listes groupées, tab-bar |
| `--radius` (10px, était 3px) | Boutons pleins, champs de formulaire |
| `--radius-pill` (999px, était 8px) | Pastilles, puces, boutons fantômes, filtres |
| `--soft-fill` | Fond des boutons « fantômes » (chevron, ⋯, crayon, Retour) : `--ink` à 7 %, lisible dans les deux thèmes |
| `--surface-raised` | Ce qui se pose au-dessus des cartes (menus, modale, tab-bar, infobulles) : un cran plus clair que `--surface` en sombre, où l'ombre ne se voit presque pas |
| `--on-accent` | Texte sur fond plein `--accent` |
| `--card-border` / `--card-shadow` | Liseré translucide + ombre douce en deux couches, dans les deux thèmes |

`color-scheme` est posé par thème : les contrôles natifs (date, listes déroulantes, défilement) suivent le thème actif.

### Règles de composants

- **Boutons** : trois familles seulement. Primaire (fond `--accent`, sans bordure), fantôme (`--soft-fill`, sans bordure), destructif (fond `--absent`, ex. « Confirmer » la suppression). Plus aucun cadre `--ink`.
- **Cibles tactiles** : ≥ 44px pour les actions fréquentes (Présent/Absent, champs, lignes de listes) ; champs en 16px pour éviter le zoom automatique iOS.
- **Statuts de carte** : pastilles distinctes. Annulé (`--absent` teinté), Terminé (neutre), En cours (`--present` avec point pulsé).
- **Listes groupées** (Préférences, Sélection de Match) : carte arrondie à lignes séparées par un filet, façon réglages mobiles.
- **Modale** : « bottom sheet » ancrée en bas sur mobile, centrée au-delà de 600px.
- **Grand écran** (≥ 900px) : listes de cartes Entraînement/Match sur deux colonnes ; les autres écrans gardent la colonne de lecture.
- **Mouvement** : transitions courtes (≤ 220ms) ; toutes neutralisées sous `prefers-reduced-motion`.
- **Focus clavier** : anneau `--accent` sur tout élément interactif via `:focus-visible` (jamais au clic).

## Style Nouvel An

**Style optionnel « Nouvel An »** (valeur stockée `NouvelAn`), « Minuit sur le village ». Comme Noël, `theme-nouvelan.css` et `app-nouvelan.css` importent Arrondi et n'ajoutent que l'habillage. Scène de nuit unique : le thème Clair/Sombre est sans effet.

Forcé une fois par appareil pour le Nouvel An 2027 (`index.html`, à la place du forçage de Noël), avec un message qui indique comment changer de style.

Décors (`js/nouvelan.js`) : compte à rebours sous l'en-tête (vœux en janvier), résolution du jour (la même pour tous, sur une note manuscrite, « Une autre » en tire une suivante), feux d'artifice (aussi lancés en touchant le ciel, plus gros si l'on maintient), mèche le long des cartes, village en pied d'écran, flûte par carte (remplie par les Présents, brisée par « Absent »), étoiles scintillantes, chapeau de fête sur le logo, pétard à la place de l'engrenage, éclat sur l'onglet courant. Aucun décor ne porte d'information à lui seul ; les animations s'arrêtent avec `prefers-reduced-motion`.

## Style Noël

**Style optionnel « Noël »**, à choisir dans Préférences > Style (valeur stockée `Noel`). Contrairement à Rectangulaire et Arrondi, ce n'est **pas** une paire de feuilles complètes : `theme-noel.css` et `app-noel.css` importent `theme-arrondi.css`/`app-arrondi.css` (`@import`) et n'ajoutent que l'habillage. Une évolution d'Arrondi profite donc automatiquement à Noël ; seules les règles propres aux fêtes vivent dans les fichiers `-noel`.

### Palette (`theme-noel.css`)

- **Accent Or**, ni rouge ni vert : rouge et vert restent réservés aux statuts Absent/Présent, qu'un accent de la même teinte rendrait ambigus. Clair `#946000` (4,8:1 sur `--bg`, 5,3:1 sur blanc), sombre `#f2c14e`. `--on-accent` passe en brun très sombre (`#2a1a00`) : le blanc sur or n'est pas lisible.
- **Fonds** : neige chaude en clair (`#f7f2eb`), nuit de sapin en sombre (`#08150f`, surfaces `#10241a`/`#173226`), avec deux lueurs (rouge baie, vert sapin ou or) en arrière-plan (`--festive-bg`).
- **Tokens propres au style** (jamais utilisés pour un statut) : `--gold-1/2/3` (dégradé de l'or brillant), `--berry`, `--pine`, `--flake` (neige), `--snow-cap` (congères), `--foil-1/2` (dorure du texte), `--card-gloss` (reflet haut des cartes), `--bulb-glow` (halo des ampoules, nul de jour).

### Brillant

- Reflet clair en haut des cartes, cadres Calendrier, formulaires et en-têtes de tableau (`--card-gloss`).
- Or « bijou » (dégradé + reflet interne + halo) sur tous les fonds pleins `--accent` d'Arrondi : boutons primaires, puces actives, onglet actif, pastilles.
- Verre (reflet haut, liseré clair) sur les boutons fantômes ; verre dépoli (`backdrop-filter`) sur la tab-bar, les menus ⚙/⋯ et la carte de connexion. La feuille modale reste **opaque** (reflet seul) : un formulaire en verre laissait transparaître le texte de la liste derrière ses champs.
- Présent/Absent gardent leurs couleurs de statut, rendues « bonbon » (reflet + ombre colorée).

### Décors

Règles communes : purement visuels (aucune information portée), `pointer-events: none`, et **figés** sous `prefers-reduced-motion` (bloc dédié en fin d'`app-noel.css` : la règle globale d'Arrondi à 1 ms ferait boucler les animations infinies à toute vitesse). Aucun décor sur un message d'erreur.

| Où | Décor |
|----|-------|
| En-tête | Village enneigé (maisons, église, sapins aux fenêtres allumées ; tuile SVG par thème) à la place du filet ; bonnet sur le losange A.S.B ; titre en feuille d'or traversé d'un reflet ; ⚙ en boule de Noël qui se balance au survol |
| Fond | Neige en deux couches (tuiles SVG aléatoires en masque, boucle sans saut) |
| Tab-bar | Congère sur l'arête haute |
| Listes | Chaque carte active est un paquet cadeau : cadre de papier à étoiles (rouge baie / vert sapin en alternance), ruban doré croisant les bords, nœud doré sur le haut (espace entre cartes porté à 40px) ; icônes de date/heure en feuille d'or (sapin, cadeau, étoile, cloche) ; adversaire en dorure ; pastilles Équipe/Compétition en étiquettes de cadeau ; « En cours » en ampoule verte |
| Calendrier | Liseré sucre d'orge sur les cadres Weekend ; étoile dorée devant chaque jour |
| Connexion | Boules suspendues, lisière de sapins enneigés, logo qui flotte |
| Interactions | « Squish » à l'appui ; gerbe de paillettes au relâchement de « Présent » ; menus qui s'ouvrent avec un ressort |
| États | Chargement : flocon doré ; vide : bonhomme de neige ; confirmation : cadeau + confettis ; Notifications : clochette qui tinte |
| Titres | Brin de houx devant les titres d'écran/section ; poignée de la feuille modale en houx |

La barre d'état du téléphone (`meta theme-color`) passe en vert sapin `#0f2a1d` en Noël (`applyAppStyle`).

**Veille et jour de Noël** (24-25 décembre, date de l'appareil) : `applyAppStyle` pose l'attribut `data-noel-jour` sur `<html>` (style Noël uniquement, retiré dans les autres styles). La neige devient dorée et un fanion « Joyeux Noël ! » pend sous le village, dans une place réservée sous l'en-tête (il ne recouvre jamais le contenu).

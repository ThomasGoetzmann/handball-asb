# Prototype — UI par rôle (issue #6)

Prototype **jetable**, ne pas fusionner tel quel dans une implémentation finale (voir `.claude/plugins/.../prototype/UI.md`, anti-patterns).

## Lancer

Ouvrir `index.html` directement dans un navigateur (double-clic) — fichier HTML/CSS/JS autonome, sans dépendance ni build.

## Ce qu'il montre

3 variantes structurellement différentes de l'UI par rôle (Joueur / Entraîneur / Admin), pour la vue "prochains Rdv" et sa gestion, indépendamment de la stack finale (Blazor WASM) :

- `?variant=A` — **Cartes + onglets bas**, fidèle au sketch fourni par Thomas : onglets Entraînement/Match, réponses agrégées (Présent/Absent/Sans réponse) visibles sur chaque carte avec chevron replier/déplier, premier Rdv à venir déplié par défaut.
- `?variant=B` — **Dashboard desktop** : sidebar Équipes, tableau matriciel joueur × Rdv pour l'Entraîneur, formulaires classiques pour l'Admin.
- `?variant=C` — **Agenda + tiroir de détail** : frise de jours, détail au tap dans un tiroir ; les Matchs sans date fixée apparaissent en puces à part, hors calendrier.

Basculer entre variantes avec les flèches ← → en haut de page (ou les flèches du clavier). Basculer le rôle simulé (Joueur/Entraîneur/Admin) avec le sélecteur en haut à droite — reflète la bascule "vue équipe / vue admin" pour un Utilisateur qui cumule Admin et Adhésions (voir CONTEXT.md).

## Question de domaine soulevée (non tranchée par ce prototype)

Le sketch fourni affiche le détail des Réponses (qui a répondu quoi, avec les noms) directement sur la carte, visible a priori pour tout le monde — pas seulement pour l'Entraîneur. Ça estompe la distinction Joueur/Entraîneur pour cet écran (variante A traite les deux rôles de façon quasi identique). À trancher : les Réponses de l'équipe sont-elles visibles par tous les Adhérents (transparence), ou seulement par l'Entraîneur/Admin ?

**Mise à jour (réaction de Thomas)** : la vue Entraîneur *va* diverger de la vue Joueur à terme — une action "Sélection d'équipe" est prévue (parmi les présents, choisir qui joue ; les non-sélectionnés deviennent disponibles en renfort pour une autre Équipe). Confirmé en v1, détail non encore précisé — voir "Not yet specified" sur la [carte](https://github.com/ThomasGoetzmann/handball-asb/issues/1). Les variantes B (tableau matriciel) et C (tiroir par Rdv) se prêtent mieux à cette extension future que la variante A (carte partagée Joueur/Entraîneur) ; pas construit dans ce prototype, seulement à garder en tête en comparant les variantes.

## Données fictives

Effectifs et compteurs (12 présents / 5 absents / 8 sans réponse) alignés sur le sketch fourni pour rester fidèle à la référence — pas représentatifs de la taille réelle d'une équipe du club (~15-18 personnes).

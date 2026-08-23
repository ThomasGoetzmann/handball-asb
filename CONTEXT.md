# Gestion de présence handball

Application permettant aux joueurs et entraîneurs d'un club de handball de déclarer leur présence/absence aux entraînements et matchs à venir, et aux entraîneurs/admins de gérer ces rendez-vous.

## Language

**Club**:
L'organisation unique gérée par l'application (Betschdorf). Il n'y a et n'y aura qu'un seul Club à gérer — pas de multi-club.

**Équipe**:
Un groupe de joueurs du Club engagé dans une compétition (ex. SM1, SM2). Porte un Créneau récurrent et une page FFHB associée pour le scraping des Matchs.
_Avoid_: Groupe, catégorie

**Utilisateur**:
Une identité de connexion unique. Porte un flag Admin global et zéro ou plusieurs Adhésions. Une même personne physique n'a jamais qu'un seul Utilisateur, quel que soit le nombre de rôles qu'elle cumule.
_Avoid_: Compte, membre

**Adhésion**:
Le lien entre un Utilisateur et une Équipe, portant un Rôle. Un Utilisateur peut avoir plusieurs Adhésions (sur des Équipes différentes, ou même plusieurs Adhésions à rôles différents sur la même Équipe — un joueur-entraîneur a une Adhésion Joueur et une Adhésion Entraîneur sur la même Équipe). L'appartenance à une Équipe est permanente jusqu'à retrait explicite ; il n'existe pas de rattachement ponctuel "pour un seul Rdv" (le cas du renfort se traite par une Adhésion normale).
_Avoid_: Membership, appartenance, inscription

**Rôle**:
Un attribut d'une Adhésion : soit Joueur, soit Entraîneur. Ce n'est jamais un attribut de l'Utilisateur — un Utilisateur peut être Entraîneur sur une Équipe et Joueur sur une autre.

**Admin**:
Un flag global sur l'Utilisateur, indépendant de toute Adhésion. Un Admin peut être "pur" (issu du comité, sans Adhésion à aucune Équipe) ou cumuler le flag avec des Adhésions Joueur/Entraîneur. Un Utilisateur qui est à la fois Admin et Joueur/Entraîneur bascule entre une vue admin et une vue équipe, mais reste un seul et même Utilisateur.

**Rdv**:
Terme générique désignant un Entraînement ou un Match **daté** (une date/heure connue). Un Rdv appartient toujours à exactement une Équipe et sollicite des Réponses de ses participants attendus.

**Entraînement**:
Un Rdv récurrent, généré automatiquement à partir du Créneau récurrent de son Équipe. Un Entraînement passé est figé et n'est plus affiché, mais ses données (dont les Réponses) restent conservées.

**Match**:
Une rencontre à venir d'une Équipe, dont l'existence et les informations (adversaire, date, heure) proviennent du calendrier officiel FFHB de la compétition de l'Équipe concernée. Un Match peut exister **sans date encore fixée** (à confirmer) — c'est le cas majoritaire en début de saison, pas une exception — auquel cas il n'est pas encore un Rdv et ne sollicite pas de Réponses ; il ne devient un Rdv qu'une fois sa date connue.

**Créneau récurrent**:
La règle (jour(s) de la semaine + heure) propre à une Équipe qui génère automatiquement ses Entraînements futurs. Modifier le Créneau récurrent met à jour tous les Entraînements futurs déjà générés à partir de lui (pas seulement ceux générés après la modification) ; l'Entraînement passé n'est jamais affecté par un changement de Créneau.
_Avoid_: Récurrence, planning

**Réponse**:
L'état d'un participant attendu vis-à-vis d'un Rdv donné. Trois valeurs strictes : Présent, Absent, Sans réponse. Il n'existe pas d'état intermédiaire ("incertain").
_Avoid_: Statut, présence (le mot "présence" désigne le domaine dans son ensemble, pas cette valeur)

**Invitation**:
Le mécanisme par lequel un Admin ou un Entraîneur donne accès à l'application à une personne, via un lien magique envoyé par email, aboutissant à la création d'un Utilisateur. Il n'y a pas de mot de passe.

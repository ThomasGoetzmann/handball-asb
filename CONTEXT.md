# Gestion de présence handball

Application permettant aux joueurs d'un club de handball de déclarer leur présence/absence aux entraînements et matchs à venir, et aux entraîneurs/admins de gérer ces rendez-vous.

## Language

**Club** _(technique : pas de table dédiée — club unique, codé en config)_:
L'organisation unique gérée par l'application (Betschdorf). Il n'y a et n'y aura qu'un seul Club à gérer — pas de multi-club.

**Équipe** _(technique : table `team`)_:
Un groupe de joueurs du Club (ex. l'unique Équipe Senior "SM"). Porte un Créneau récurrent commun à tous ses membres. Peut être engagée dans plusieurs Compétitions FFHB à la fois (ex. SM joue en SM1 et en SM2, voire une Coupe) — voir Compétition.
_Avoid_: Groupe, catégorie

**Compétition** _(technique : table `competition`, `team_id` FK NOT NULL vers `team`, `ffhb_url` nullable)_:
Une compétition FFHB (ex. SM1, SM2, ou une Coupe) dans laquelle une Équipe est engagée ; porte sa propre page FFHB source pour le scraping des Matchs. Une Équipe peut être engagée dans plusieurs Compétitions simultanément. Une Compétition peut aussi être purement manuelle (`ffhb_url` vide), sans aucune page FFHB à scraper — cas des catégories jeunes qui fonctionnent en Tournois plutôt qu'en championnat (voir Tournoi). Un Match appartient à exactement une Compétition mais reste rattaché à l'unique Équipe pour l'audience des Réponses (Adhésion/RLS de l'Équipe inchangées).

**Utilisateur** _(technique : table `user`, `id` = `auth.users.id`)_:
Une identité de connexion unique. Créé directement par un Entraîneur actif (sur n'importe quelle Équipe) ou un Admin, à partir d'un simple email et d'un nom d'affichage initial — sans aucune Adhésion à la création. La personne créée se connecte ensuite elle-même (email seul, sans mot de passe, sans lien à transmettre) mais ne voit aucun Rdv jusqu'à ce qu'une Adhésion lui soit attribuée. Porte un Blocage éventuel, un nom d'affichage (modifiable par l'Utilisateur lui-même à tout moment ; un Utilisateur détenant la Permission `gerer_utilisateurs` peut aussi corriger le nom d'un tiers depuis l'écran Gestion d'équipes) et zéro ou plusieurs Adhésions/Rôles globaux. Une même personne physique n'a jamais qu'un seul Utilisateur, quel que soit le nombre de Rôles qu'elle cumule.
_Avoid_: Compte, membre

**Adhésion** _(technique : table `membership`, `role_id` FK vers `role`)_:
Le lien entre un Utilisateur et une Équipe, portant un Rôle (Joueur ou Entraîneur, les deux seuls Rôles scopés Équipe — voir Rôle). Un Utilisateur peut avoir plusieurs Adhésions (sur des Équipes différentes, ou même plusieurs Adhésions à rôles différents sur la même Équipe — un joueur-entraîneur a une Adhésion Joueur et une Adhésion Entraîneur sur la même Équipe). Ajoutée ou retirée à tout moment par un Utilisateur détenant la Permission `gerer_adhesions` sur l'Équipe concernée — jamais par l'Utilisateur lui-même. L'appartenance à une Équipe est permanente jusqu'à retrait explicite (technique : marquage via `end_date` nullable, jamais de suppression physique) ; un Rôle déjà retiré peut être redonné plus tard en réouvrant la même Adhésion (pas une nouvelle période distincte — aucun historique multi-périodes). Il n'existe pas de rattachement ponctuel "pour un seul Rdv" (le cas du renfort se traite par une Adhésion normale).
_Avoid_: Membership, appartenance, inscription

**Rôle** _(technique : table `role` (`name`, `scope_type` `equipe`/`club`), table `role_permission` (grille Rôle→Permission))_:
Un rôle configurable, associé à un ensemble de Permissions (voir Permission) — jamais d'assignation individuelle de Permission hors Rôle (v1). Cinq Rôles existent. Joueur et Entraîneur sont scopés Équipe (`scope_type = 'equipe'`) : portés par une Adhésion (`membership.role_id`), jamais un attribut direct de l'Utilisateur — un Utilisateur peut être Entraîneur sur une Équipe et Joueur sur une autre. Bénévole, Responsable et Admin sont scopés Club (`scope_type = 'club'`) : portés directement par l'Utilisateur via `user_role`, sans Adhésion — voir Admin, Bénévole, Responsable.

**Permission** _(technique : table `permission` (`name`, `category`, `description`), vérifiée uniformément par la fonction `SECURITY DEFINER` `has_permission(user_id, permission_name, team_id par défaut null)`)_:
Une action précise qu'un Rôle autorise (ex. `gerer_rdv`, `voir_statistiques`, `gerer_utilisateurs`). Toute policy RLS du projet appelle `has_permission` — aucun bypass caché pour l'Admin, qui est un Rôle comme un autre avec un listing explicite de ses Permissions dans `role_permission`.
_Avoid_: Droit, autorisation (« Permission » est le terme technique retenu)

**Bénévole** _(technique : Rôle global au Club, table `user_role`)_:
Un Rôle global au Club (scope_type `club`), sans Adhésion associée, pour une personne qui aide ponctuellement le Club (buvette, arbitrage, transport…) sans faire partie de l'encadrement d'une Équipe. Ne porte aucune Permission pour l'instant (v1, grille vide dans `role_permission`) — futures Permissions "Organisation" prévues avec le modèle des postes bénévoles.

**Responsable** _(technique : Rôle global au Club, table `user_role`, sur-ensemble de Bénévole dupliqué à plat dans `role_permission` — pas de hiérarchie type `parent_role_id`)_:
Un Rôle global au Club au-dessus de Bénévole (ex. "Responsable bénévoles"), pour coordonner d'autres Bénévoles. Porte `voir_statistiques` (issue #159, comme l'Admin) : voit systématiquement toutes les Équipes du Club en lecture, y compris celles sans aucune Adhésion — nécessaire pour que le sélecteur d'Équipe de l'écran Entraînement lui liste bien toutes les Équipes. Gère aussi les Membres aux côtés de l'Admin (issue #174) : créer un Utilisateur, attribuer/retirer une Adhésion Joueur/Entraîneur, poser un Blocage, attribuer/retirer le Rôle global Bénévole ou Responsable à un tiers — jamais le Rôle Admin, qui reste hors UI (voir Admin).

**Admin** _(technique : Rôle global au Club, table `user_role` — remplace l'ex-colonne `user.is_admin`)_:
Un Rôle global au Club (scope_type `club`), indépendant de toute Adhésion, avec un listing explicite de Permissions dans `role_permission` (toutes sauf `gerer_selection_match` et `renseigner_presence`, réservées respectivement à l'Entraîneur et au Joueur — décision actée, pas un oubli). Un Admin peut être "pur" (issu du comité, sans Adhésion à aucune Équipe) ou cumuler ce Rôle avec des Adhésions Joueur/Entraîneur. Un Utilisateur qui est à la fois Admin et Joueur/Entraîneur bascule entre une vue admin et une vue équipe, mais reste un seul et même Utilisateur.

**Blocage** _(technique : colonne `user.blocked`, doublée côté Auth par `banned_until` sur `auth.users`)_:
Un flag global sur l'Utilisateur, posé ou retiré uniquement par un Admin (jamais par un Entraîneur), qui coupe entièrement sa capacité à se connecter à l'application. Indépendant des Adhésions : un Utilisateur bloqué garde ses Adhésions existantes intactes, elles reprennent effet dès le déblocage. À ne pas confondre avec le retrait d'une Adhésion, qui masque du contenu sans empêcher la connexion. Un Utilisateur bloqué disparaît de l'écran Gestion d'équipes vu par un Entraîneur (rien à y faire sans les droits Admin) ; l'Admin continue de tous les voir, pour pouvoir les débloquer.
_Avoid_: Désactivation, ban

**Rdv** _(technique : pas de table dédiée — concept générique recouvrant une ligne `training` ou `match` datée, càd `starts_at` non nul)_:
Terme générique désignant un Entraînement ou un Match **daté** (une date/heure connue). Un Rdv appartient toujours à exactement une Équipe et sollicite des Réponses de ses participants attendus. Le masquage d'un Rdv passé dans les listes Match/Entraînement suit la préférence « Cacher les rdv passés » (⚙ Préférences, valeur par défaut « Dès le lendemain », stockage local par appareil comme les autres préférences d'affichage) : dès le lendemain calendaire, après 1 jour, une semaine ou un mois, ou jamais. Un Rdv encore affiché après son heure de fin réelle (Entraînement) ou de début réelle (Match, qui n'a pas de fin) passe à l'état Terminé.

**Terminé** _(technique : calculé à la volée — `ends_at` (Entraînement) ou `starts_at` (Match) déjà dépassé, indépendant de la préférence de masquage ci-dessus)_:
État en lecture seule d'un Rdv passé encore affiché : détail toujours consultable (dont qui a répondu Présent/Absent), mais la Réponse du Joueur pour lui-même n'est plus modifiable. Signalé par un badge « Terminé » (style atténué, comme un Rdv annulé, mais texte distinct pour ne pas laisser croire à une Annulation). N'affecte aucune action Entraîneur/Admin (éditer, annuler, supprimer, rétablir, saisir la Réponse d'un tiers), toujours possibles sans limite de temps.
_Avoid_: Passé, figé (ambigus depuis que le masquage est configurable — utiliser Terminé pour cet état d'affichage précis)

**Entraînement** _(technique : table `training`)_:
Un Rdv récurrent, généré automatiquement à partir du Créneau récurrent de son Équipe. La visibilité d'un Entraînement passé suit la préférence « Cacher les rdv passés » (voir Rdv) ; une fois masqué, ses données (dont les Réponses) restent conservées.

**Annulation** _(technique : table `training_cancellation`, colonnes `start_date`/`end_date`/`reason`/`created_by`)_:
Le retrait d'un ou plusieurs Entraînements sur une plage de dates (une occurrence ponctuelle = plage d'un jour), décidé par un Entraîneur/Admin, avec un motif facultatif (affiché aux joueurs, défaut « Entraînement annulé » sinon). Un Entraînement déjà matérialisé et annulé n'est jamais supprimé — ses Réponses restent conservées, et il reste rétablissable. Deux Annulations peuvent en théorie couvrir la même date (rétablir puis ré-annuler sur une période différente) ; c'est alors le motif de l'Annulation la plus récente qui prévaut.
_Avoid_: Suppression, retrait (d'Entraînement)

**Match** _(technique : table `match`, `competition_id` FK NOT NULL vers `competition`, `team_id` conservé)_:
Une rencontre à venir d'une Équipe, dont l'existence et les informations (adversaire, date, heure) proviennent du calendrier officiel FFHB de sa Compétition. Un Match appartient toujours à exactement une Compétition, mais reste rattaché à l'unique Équipe via `team_id` (scope Adhésion/RLS inchangé). Un Match peut exister **sans date encore fixée** (à confirmer) — c'est le cas majoritaire en début de saison, pas une exception — auquel cas il n'est pas encore un Rdv et ne sollicite pas de Réponses ; il ne devient un Rdv qu'une fois sa date connue, mais sa Journée (voir Journée) sert dès ce moment à le positionner dans la liste et à estimer une fenêtre de date probable. Identifié côté FFHB par une clé stable, unique sur l'ensemble de la plateforme FFHB toutes Compétitions confondues (technique : colonne `ext_match_id`, appelée `ext_rencontreId` dans la recherche de scraping). Le Tournoi (catégories jeunes) est un cas particulier de Match, saisi manuellement — voir Tournoi.

**Journée** _(technique : colonnes `journee_numero`/`estimated_window_start`/`estimated_window_end` sur `match`, renseignées uniquement pour `source = 'ffhb_scraping'`, rapprochées pendant le scraping HTML depuis le JSON FFHB — pas de table dédiée)_:
Le tour de championnat FFHB auquel appartient un Match, avec un numéro et une fenêtre de dates (`date_debut`/`date_fin`) déjà fixée par la FFHB pour chaque Journée de la Compétition — y compris celles dont aucun Match du Club n'est encore daté. Sert à positionner un Match sans date encore fixée à sa place naturelle dans la liste (tri sur le début de sa fenêtre, comparable entre les Compétitions parallèles d'une même Équipe, ex. SM1/SM2) et à afficher à l'utilisateur une estimation tant que la date exacte n'est pas connue (ex. « Date à confirmer · vers le 18-20 sept. »). Ne s'applique pas au Tournoi (catégories jeunes), qui n'a pas de championnat FFHB scrapable — voir Tournoi.
_Avoid_: Tour, round, ronde

**Tournoi** _(technique : un Match comme un autre — table `match`, `source = 'manual'`, rattaché à une Compétition manuelle sans `ffhb_url`)_:
Un Match saisi à la main pour une catégorie jeune (BabyHand, École de Hand) sans championnat FFHB scrapable : ces catégories fonctionnent par rassemblements ponctuels multi-clubs (format Hand à 4), jamais publiés sur un calendrier FFHB centralisé pour le Bas-Rhin. `opponent` porte alors une description libre de l'événement plutôt qu'un adversaire unique (ex. "Tournoi à Haguenau, plusieurs clubs") ; `is_home` et l'identifiant FFHB (`ext_match_id`) restent vides. Sollicite des Réponses exactement comme un Match classique — un enfant se connecte avec son propre Utilisateur (pas de compte "parent" séparé).
_Avoid_: Plateau, regroupement, festival, tournoi festif (vocabulaire FFHB/Comité départemental — "Tournoi" est le terme retenu pour l'app)

**Créneau récurrent** _(technique : table `recurring_slot`)_:
La règle (jour(s) de la semaine + heure) propre à une Équipe qui génère automatiquement ses Entraînements futurs. Modifier le Créneau récurrent met à jour tous les Entraînements futurs déjà générés à partir de lui (pas seulement ceux générés après la modification) ; l'Entraînement passé n'est jamais affecté par un changement de Créneau.
_Avoid_: Récurrence, planning

**Réponse** _(technique : table `response`, colonne `value`)_:
L'état d'un participant attendu vis-à-vis d'un Rdv donné. Trois valeurs strictes : Présent, Absent, Sans réponse. Il n'existe pas d'état intermédiaire ("incertain"). Techniquement, seules les valeurs Présent/Absent sont stockées (`present`/`absent`) ; Sans réponse correspond à l'absence de ligne, et annuler sa Réponse supprime la ligne. Auto-déclarer sa propre Réponse est réservé au Rôle Joueur — un Entraîneur/Admin sans Adhésion Joueur sur l'Équipe ne peut pas se marquer lui-même (un joueur-entraîneur le peut via son Adhésion Joueur). Saisir la Réponse d'un tiers (`entered_by_user_id`) reste ouvert à l'Entraîneur/Admin, hors scope #20.
_Avoid_: Statut, présence (le mot "présence" désigne le domaine dans son ensemble, pas cette valeur)

**Sélection** _(technique : table `match_selection`, `response_id` FK unique → `response.id` ON DELETE CASCADE, `selected_by` nullable)_:
Le sous-ensemble des Réponses Présent à un Match retenu par l'Entraîneur pour constituer l'équipe qui joue. Sélectionnable uniquement parmi les Réponses Présent — jamais depuis Absent/Sans réponse. La Sélection suit la Réponse, pas l'inverse : si la Réponse repasse à Sans réponse, la ligne `response` disparaît et la Sélection est supprimée avec elle (FK) ; si elle repasse à Absent, la Sélection correspondante est supprimée en même temps par le code applicatif. Modifiable par l'Entraîneur de l'Équipe ou un Admin (mêmes acteurs que les autres actions de gestion d'Équipe/Rdv) jusqu'à ce que le Match soit passé, puis figée comme les Réponses passées. Visible immédiatement par tous les Adhérents de l'Équipe dès qu'un Joueur est sélectionné, pas de brouillon/publication séparée. `selected_by` est mis à `NULL` par l'Anonymisation d'une Saison passée (la ligne `match_selection` elle-même n'est jamais supprimée par ce mécanisme).
_Avoid_: Composition, effectif

**Double sélection** _(technique : calculé à la volée — pas de colonne ni de table dédiée, comparaison entre `match_selection` de Matchs de même `team_id` mais de `competition_id` différents)_:
Situation où un même Joueur est Sélectionné sur au moins deux Matchs d'une même Équipe (Compétitions différentes, ex. SM1 et SM2) tombant sur le même weekend (vendredi, samedi et dimanche d'une même semaine civile — jour entier, sans distinction d'heure). Basée uniquement sur des Sélections confirmées, jamais sur une simple Réponse Présent ; compte même si l'un des Matchs est déjà Terminé, la Sélection passée restant un fait pertinent. Ne s'applique jamais entre deux Équipes différentes (cas du renfort, hors périmètre), ni à un Match tombant en semaine (lundi-jeudi), même s'il coïncide avec un autre Match. Signalée à l'Entraîneur sur l'écran de Sélection, à titre purement informatif : n'empêche jamais de sélectionner un Joueur.
_Avoid_: Conflit de sélection, chevauchement (jugés trop négatifs/normatifs pour ce qui reste une simple information de planning)

**Saison** _(technique : pas de colonne dédiée — dérivée par calcul depuis `starts_at`, pivot au 1er juillet)_:
La période handball d'une Équipe, du 1er juillet au 30 juin suivant. Juillet est toujours hors compétition (« commence au plus tôt début août, finit au plus tard fin juin »), ce qui donne une frontière sans ambiguïté. Sert à classer un Rdv (Entraînement ou Match) et à déterminer l'éligibilité d'une Anonymisation : seule une Saison entièrement écoulée (1er juillet suivant déjà franchi) peut être anonymisée, jamais la Saison en cours.

**Anonymisation** _(technique : colonne `response.anon_token` (uuid, sans FK), `response.user_id`/`entered_by_user_id` mis à `NULL`, `match_selection.selected_by` mis à `NULL` (sans jeton), table `season_anonymization` (`season_start_date`, `performed_by`, `performed_at`))_:
Action manuelle réservée à un Admin qui coupe le lien entre les Réponses (Entraînement et Match) d'une Saison passée et l'Utilisateur qui les a produites, tout en gardant un comptage par personne possible (jeton anonyme, stable uniquement pour l'exécution en cours — aucune table de correspondance conservée, aucune corrélation possible entre deux exécutions). Traite dans la même exécution les Sélections (`match_selection.selected_by`, qui identifie l'Entraîneur/Admin ayant constitué la Sélection) des Matchs de la Saison anonymisée : mis à `NULL` directement, sans jeton, aucun comptage par Entraîneur-ayant-sélectionné n'étant nécessaire à ce jour ; le compteur retourné reste scopé aux Réponses. Objectif RGPD ; reconnu comme une limite non absolue dans un groupe de la taille du Club (ré-identification possible de tête par un Admin qui connaît l'effectif).
_Avoid_: Purge, suppression (les lignes `training`/`match` elles-mêmes ne sont jamais supprimées, seule la Réponse est anonymisée)

**Taux de présence** _(technique : calculé à la volée — pas de colonne ni de table dédiée)_:
Le ratio de Réponses Présent d'un Joueur sur l'ensemble des Entraînements passés de la Saison en cours (Présent + Absent + Sans réponse comptent au dénominateur), à l'exclusion des Entraînements annulés (jamais sollicité de Réponse). Affiché uniquement à l'Entraîneur/Admin de l'Équipe, dans un tableau agrégé de l'écran Statistiques (une ligne par Joueur ayant une Adhésion Joueur active, triable par colonne) ; jamais consultable par un Joueur pour lui-même. Ne s'applique pas aux Matchs, dont l'indicateur équivalent est un simple décompte de Sélections de la Saison (pas un ratio). Écran dédié (⚙ → Statistiques) plutôt qu'une section de l'écran Équipe : revirement volontaire sur la résolution initiale de #95, décidé sur #121.
_Avoid_: taux de présences (Match), assiduité

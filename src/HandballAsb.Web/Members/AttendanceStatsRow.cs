namespace HandballAsb.Web.Members;

/// <summary>
/// Une ligne de la section Taux de présence de l'écran Statistiques (issue #121, résolution #95) —
/// un Joueur actif d'une Équipe, sur la Saison en cours. Pas un modèle Postgrest : construit par
/// <see cref="MembersService"/> à partir de `training`/`response`/`match`/`match_selection`/`membership`.
/// </summary>
public sealed record AttendanceStatsRow(
    Guid UserId,
    string DisplayName,
    int PresentTrainingCount,
    int TotalTrainingCount,
    IReadOnlyList<CompetitionSelectionStat> SelectionsByCompetition,
    // Fiabilité (retour utilisateur post-livraison, hors résolution #95) : a-t-il répondu du tout
    // (Présent OU Absent), sur les Entraînements ET Matchs passés de la Saison — indépendant de la
    // valeur de la Réponse, contrairement à PresentTrainingCount.
    int RespondedRdvCount,
    int TotalRdvCount,
    // Colonne « Autre » : null si l'Équipe n'a aucun Match créé à la main sur la Saison.
    OtherSelectionStat? OtherSelections = null);

/// <summary>
/// Cellule « Sélections / Matchs connus » d'une Compétition pour un Joueur (écran Statistiques) :
/// toujours sur la Saison entière, jamais filtrée par le Mois de départ. Une même liste (mêmes
/// Compétitions, même ordre) pour tous les Joueurs d'une Équipe — seules les Compétitions ayant
/// au moins un Match connu y figurent.
/// </summary>
public sealed record CompetitionSelectionStat(Guid CompetitionId, string Label, int SelectionCount, int KnownMatchCount);

/// <summary>
/// Cellule « Sélections / Matchs connus » de la colonne « Autre » : les Matchs créés à la main
/// (amical, coupe, Tournoi…), quelle que soit leur Compétition, mêmes règles que <see cref="CompetitionSelectionStat"/>.
/// </summary>
public sealed record OtherSelectionStat(int SelectionCount, int KnownMatchCount);

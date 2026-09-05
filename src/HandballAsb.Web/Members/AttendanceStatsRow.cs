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
    int SelectionCount,
    // Fiabilité (retour utilisateur post-livraison, hors résolution #95) : a-t-il répondu du tout
    // (Présent OU Absent), sur les Entraînements ET Matchs passés de la Saison — indépendant de la
    // valeur de la Réponse, contrairement à PresentTrainingCount.
    int RespondedRdvCount,
    int TotalRdvCount);

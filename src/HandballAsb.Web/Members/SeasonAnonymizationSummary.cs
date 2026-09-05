namespace HandballAsb.Web.Members;

/// <summary>
/// Une ligne de la section Anonymisation RGPD de l'écran Membres (issue #117) — une Saison passée
/// entièrement écoulée, avec le nombre de Réponses encore identifiées et le dernier passage
/// d'Anonymisation le cas échéant. Pas un modèle Postgrest : construit par
/// <see cref="MembersService"/> à partir de `training`/`match`/`response`/`season_anonymization`.
/// </summary>
public sealed record SeasonAnonymizationSummary(
    DateTime SeasonStartDate,
    int PendingResponseCount,
    DateTime? LastPerformedAt,
    string? LastPerformedByDisplayName);

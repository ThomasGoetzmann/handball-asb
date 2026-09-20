namespace HandballAsb.Web.Calendrier;

/// <summary>
/// Un Match tel qu'affiché sur l'écran Calendrier (issue #190) : toutes les Équipes/Compétitions du
/// Club confondues (pas seulement celles de l'Utilisateur courant), d'où le nom/label déjà résolus
/// plutôt que de simples FK — contrairement à <see cref="Matches.MatchCardViewModel"/>, pas de
/// Réponses agrégées (écran en lecture seule, sans notion de Rdv personnel).
/// </summary>
public sealed record CalendrierMatchRow(
    Guid MatchId,
    DateTime? StartsAt,
    DateTime? EstimatedWindowStart,
    DateTime? EstimatedWindowEnd,
    string TeamName,
    string CompetitionLabel,
    string? Opponent,
    bool? IsHome,
    bool Cancelled);

namespace HandballAsb.Web.Matches;

/// <summary>
/// Une carte Match affichée à l'écran, avec les Réponses agrégées (spec §7.1, issue #22).
/// Contrairement à l'Entraînement, un Match est toujours une ligne réelle (seed ou scraper,
/// jamais généré côté client) : pas d'équivalent occurrence virtuelle, donc pas de MatchId nul.
/// StartsAt nul = pas encore fixé, pas encore un Rdv (CONTEXT.md) — affiché à part par MatchesTab.
/// Pas un modèle Postgrest : construit par <see cref="MatchService"/> à partir de plusieurs tables.
/// </summary>
// Source pilote l'affichage de "Modifier" (issue #27, réservé aux Matchs manuels — un Match scrapé
// se corrige via le re-scrape, pas ici).
public sealed record MatchCardViewModel(
    Guid MatchId,
    DateTime? StartsAt,
    string CompetitionLabel,
    string? Opponent,
    bool? IsHome,
    string? Location,
    double? LocationLat,
    double? LocationLon,
    string Source,
    bool Cancelled,
    IReadOnlyList<string> PresentNames,
    IReadOnlyList<string> AbsentNames,
    IReadOnlyList<string> UnknownNames,
    string? MyResponse);

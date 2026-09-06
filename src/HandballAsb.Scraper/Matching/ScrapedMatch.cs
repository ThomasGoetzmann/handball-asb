namespace HandballAsb.Scraper.Matching;

/// <summary>
/// Un Match du club, prêt à être upserté (clé <see cref="ExtMatchId"/> = ext_rencontreId FFHB).
/// JourneeNumero/EstimatedWindowStart/EstimatedWindowEnd (Journée, CONTEXT.md, issue #158) servent à
/// positionner et afficher un Match pas encore daté — EstimatedWindow* reste nul si la journée
/// correspondante n'a pas été trouvée (voir MatchMapper.Map).
/// </summary>
public sealed record ScrapedMatch(
    string ExtMatchId,
    DateTimeOffset? StartsAt,
    string Opponent,
    bool IsHome,
    string? Location,
    int JourneeNumero,
    DateTime? EstimatedWindowStart,
    DateTime? EstimatedWindowEnd,
    double? Lat = null,
    double? Lon = null);

namespace HandballAsb.Scraper.Matching;

/// <summary>Un Match du club, prêt à être upserté (clé <see cref="ExtMatchId"/> = ext_rencontreId FFHB).</summary>
public sealed record ScrapedMatch(
    string ExtMatchId,
    DateTimeOffset? StartsAt,
    string Opponent,
    bool IsHome,
    string? Location,
    double? Lat = null,
    double? Lon = null);

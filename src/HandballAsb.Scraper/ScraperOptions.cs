namespace HandballAsb.Scraper;

/// <summary>
/// Constantes propres au club de Betschdorf (CONTEXT.md : Club "codé en config",
/// pas de table dédiée) —
/// <see cref="ExtStructureId"/> est l'identifiant FFHB du club, stable quelle que soit la Compétition
/// (research §5.5), donc jamais lu depuis `competition`.
/// </summary>
public sealed record ScraperOptions(string ClubName, string ExtStructureId)
{
    public static readonly ScraperOptions Betschdorf = new(ClubName: "BETSCHDORF", ExtStructureId: "1393");
}

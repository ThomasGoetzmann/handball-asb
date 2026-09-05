namespace HandballAsb.Scraper.Ffhb;

/// <summary>
/// Un match tel qu'exposé par le flux iCal officiel FFHB (research §2.3) —
/// ne couvre que les Matchs déjà datés, mais porte la salle complète (adresse),
/// absente du scraping HTML. Lat/Lon (champ GEO, issue #113) : null quand le flux ne les porte pas.
/// </summary>
public sealed record FfhbIcsEvent(
    string ExtRencontreId, DateTimeOffset StartUtc, string? Location, double? Lat = null, double? Lon = null);

namespace HandballAsb.Scraper.Ffhb;

/// <summary>
/// Un match tel qu'exposé par le flux iCal officiel FFHB (research §2.3) —
/// ne couvre que les Matchs déjà datés, mais porte la salle complète (adresse),
/// absente du scraping HTML.
/// </summary>
public sealed record FfhbIcsEvent(string ExtRencontreId, DateTimeOffset StartUtc, string? Location);

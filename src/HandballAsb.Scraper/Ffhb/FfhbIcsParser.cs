using Ical.Net;

namespace HandballAsb.Scraper.Ffhb;

/// <summary>
/// Parsing du flux iCal officiel FFHB via Ical.Net (dépliage de lignes RFC 5545, résolution
/// TZID/VTIMEZONE) — trop de cas limites pour un parseur maison fiable, voir HandballAsb.Scraper.csproj.
/// Pure — prend le contenu .ics déjà téléchargé en entrée.
/// </summary>
public static class FfhbIcsParser
{
    public static IReadOnlyList<FfhbIcsEvent> Parse(string ics)
    {
        var calendar = Calendar.Load(ics) ?? throw new FfhbScrapingException("Flux iCal invalide ou vide.");
        var events = new List<FfhbIcsEvent>();

        foreach (var calendarEvent in calendar.Events)
        {
            // L'ext_rencontreId n'est pas un champ dédié du VEVENT, seulement présent dans l'URL de
            // la fiche de match (research §2.3) — un événement sans URL exploitable, ou sans DTSTART,
            // est ignoré : le flux iCal n'est qu'un enrichissement, la source d'existence du Match
            // reste le HTML.
            var extRencontreId = FfhbUrls.ExtractRencontreId(calendarEvent.Url?.ToString());
            if (extRencontreId is null || calendarEvent.Start is null)
            {
                continue;
            }

            events.Add(new FfhbIcsEvent(
                ExtRencontreId: extRencontreId,
                StartUtc: new DateTimeOffset(calendarEvent.Start.AsUtc, TimeSpan.Zero),
                Location: string.IsNullOrWhiteSpace(calendarEvent.Location) ? null : calendarEvent.Location,
                Lat: calendarEvent.GeographicLocation?.Latitude,
                Lon: calendarEvent.GeographicLocation?.Longitude));
        }

        return events;
    }
}

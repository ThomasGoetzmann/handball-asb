using HandballAsb.Scraper.Ffhb;

namespace HandballAsb.Scraper.Matching;

/// <summary>
/// Fusionne le scraping HTML (source de l'existence et de l'adversaire de chaque Match,
/// y compris pas encore datés) avec le flux iCal (source principale de la date,
/// plus riche : salle complète — spec §6.1).
/// Pure — aucun accès réseau ni base de données.
/// </summary>
public static class MatchMapper
{
    public static IReadOnlyList<ScrapedMatch> Map(
        string clubName,
        IEnumerable<FfhbRencontre> rencontres,
        IReadOnlyDictionary<string, FfhbIcsEvent> icsEventsByExtRencontreId)
    {
        var matches = new List<ScrapedMatch>();

        foreach (var rencontre in rencontres)
        {
            var isHome = IsClubTeam(rencontre.Equipe1Libelle, clubName);
            var isAway = IsClubTeam(rencontre.Equipe2Libelle, clubName);
            if (!isHome && !isAway)
            {
                // Ne devrait pas arriver (la poule scrapée est déjà celle du club), garde-fou silencieux.
                continue;
            }

            var icsEvent = icsEventsByExtRencontreId.GetValueOrDefault(rencontre.ExtRencontreId);
            matches.Add(new ScrapedMatch(
                ExtMatchId: rencontre.ExtRencontreId,
                StartsAt: icsEvent?.StartUtc ?? rencontre.Date,
                Opponent: isHome ? rencontre.Equipe2Libelle : rencontre.Equipe1Libelle,
                IsHome: isHome,
                Location: icsEvent?.Location,
                Lat: icsEvent?.Lat,
                Lon: icsEvent?.Lon));
        }

        return matches;
    }

    private static bool IsClubTeam(string equipeLibelle, string clubName) =>
        equipeLibelle.StartsWith(clubName, StringComparison.OrdinalIgnoreCase);
}

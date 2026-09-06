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
        IReadOnlyDictionary<string, FfhbIcsEvent> icsEventsByExtRencontreId,
        IReadOnlyList<FfhbJournee> journees)
    {
        var journeeByNumero = journees.ToDictionary(j => j.Numero);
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
            // Journée non trouvée : cas défensif (pas une rupture de schéma, contrairement à un champ
            // JSON manquant) — la fenêtre estimée reste simplement nulle plutôt que de faire échouer
            // tout le scraping.
            var journee = journeeByNumero.GetValueOrDefault(rencontre.JourneeNumero);
            matches.Add(new ScrapedMatch(
                ExtMatchId: rencontre.ExtRencontreId,
                StartsAt: icsEvent?.StartUtc ?? rencontre.Date,
                Opponent: isHome ? rencontre.Equipe2Libelle : rencontre.Equipe1Libelle,
                IsHome: isHome,
                Location: icsEvent?.Location,
                JourneeNumero: rencontre.JourneeNumero,
                EstimatedWindowStart: journee?.DateDebut,
                EstimatedWindowEnd: journee?.DateFin,
                Lat: icsEvent?.Lat,
                Lon: icsEvent?.Lon));
        }

        return matches;
    }

    /// <summary>Réutilisé par ScraperRunner (issue #157) pour retrouver la poule du club sans dupliquer la règle.</summary>
    public static bool IsClubTeam(string equipeLibelle, string clubName) =>
        equipeLibelle.StartsWith(clubName, StringComparison.OrdinalIgnoreCase);
}

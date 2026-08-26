using HandballAsb.Scraper.Ffhb;
using HandballAsb.Scraper.Matching;
using HandballAsb.Scraper.Models;
using HandballAsb.Scraper.Repositories;

namespace HandballAsb.Scraper;

/// <summary>
/// Orchestre un run complet (spec §6.3) : pour chaque `competition`, iCal en primaire (enrichissement
/// salle, spec §6.1) + scraping HTML de toutes les journées (source de l'existence/adversaire, y
/// compris les Matchs pas encore datés), puis upsert par `ext_match_id`.
/// </summary>
public sealed class ScraperRunner(
    ICompetitionRepository competitionRepository,
    IFfhbHtmlClient htmlClient,
    IFfhbIcsClient icsClient,
    IMatchRepository matchRepository,
    ScraperOptions options)
{
    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        var competitions = await competitionRepository.GetAllAsync(cancellationToken);
        foreach (var competition in competitions)
        {
            if (competition.FfhbUrl is null)
            {
                Console.Error.WriteLine($"Compétition « {competition.Label} » sans ffhb_url, ignorée.");
                continue;
            }

            try
            {
                await ScrapeCompetitionAsync(competition, competition.FfhbUrl, cancellationToken);
            }
            catch (Exception ex)
            {
                // Une compétition en échec ne doit pas empêcher le scraping des autres.
                Console.Error.WriteLine($"Échec du scraping de « {competition.Label} » ({competition.FfhbUrl}) : {ex.Message}");
            }
        }
    }

    private async Task ScrapeCompetitionAsync(CompetitionRow competition, string competitionUrl, CancellationToken cancellationToken)
    {
        var icsEventsByExtRencontreId = await FetchIcsEventsAsync(competition, competitionUrl, cancellationToken);
        var rencontres = await FetchAllRencontresAsync(competitionUrl, cancellationToken);

        var scrapedMatches = MatchMapper.Map(options.ClubName, rencontres, icsEventsByExtRencontreId);
        if (scrapedMatches.Count == 0)
        {
            // Rupture de schéma probable (aucun match du club sur aucune journée) plutôt qu'une
            // vraie absence de calendrier — voir research §5.3 : ne jamais écrire de données vides.
            throw new FfhbScrapingException($"Aucun Match trouvé pour « {competition.Label} ».");
        }

        var rows = scrapedMatches
            .Select(match => new MatchRow
            {
                TeamId = competition.TeamId,
                CompetitionId = competition.Id,
                StartsAt = match.StartsAt?.UtcDateTime,
                Opponent = match.Opponent,
                IsHome = match.IsHome,
                Location = match.Location,
                ExtMatchId = match.ExtMatchId,
            })
            .ToList();

        // Spec §3.2 : un Rdv manuel (ici, un Match scrapé dont l'Entraîneur/Admin a corrigé la date
        // à la main, ex. report tardif pas encore propagé côté FFHB) n'est jamais écrasé par une
        // resynchronisation auto/scraping — repéré par `source = 'manual'` en base.
        var lockedExtMatchIds = await matchRepository.GetManuallyLockedExtMatchIdsAsync(
            rows.Select(r => r.ExtMatchId!).ToList(), cancellationToken);
        var rowsToUpsert = rows.Where(r => !lockedExtMatchIds.Contains(r.ExtMatchId!)).ToList();
        if (lockedExtMatchIds.Count > 0)
        {
            Console.WriteLine($"{lockedExtMatchIds.Count} Match(s) verrouillé(s) manuellement ignoré(s) pour « {competition.Label} ».");
        }

        if (rowsToUpsert.Count > 0)
        {
            await matchRepository.UpsertAsync(rowsToUpsert, cancellationToken);
        }

        Console.WriteLine($"{rowsToUpsert.Count} Match(s) upserté(s) pour « {competition.Label} ».");
    }

    private async Task<Dictionary<string, FfhbIcsEvent>> FetchIcsEventsAsync(CompetitionRow competition, string competitionUrl, CancellationToken cancellationToken)
    {
        try
        {
            var extCompetitionId = FfhbUrls.ExtractCompetitionId(competitionUrl);
            var icsUrl = FfhbUrls.BuildIcsUrl(extCompetitionId, options.ExtStructureId);
            var events = await icsClient.FetchAsync(icsUrl, cancellationToken);
            return events.ToDictionary(e => e.ExtRencontreId);
        }
        catch (Exception ex)
        {
            // Le flux iCal n'est qu'un enrichissement (salle complète, spec §6.1) : son
            // indisponibilité ne doit pas empêcher la découverte des Matchs par le HTML.
            Console.Error.WriteLine($"Flux iCal indisponible pour « {competition.Label} », poursuite sans enrichissement : {ex.Message}");
            return new Dictionary<string, FfhbIcsEvent>();
        }
    }

    /// <summary>
    /// Itère les 22 (en pratique) journées de la poule pour obtenir la liste complète des Matchs,
    /// y compris ceux pas encore datés (research §5.2-A). Le nombre de journées et l'ext_pouleId
    /// sont lus sur la page de compétition elle-même (pas de configuration à câbler par poule).
    /// </summary>
    private async Task<IReadOnlyList<FfhbRencontre>> FetchAllRencontresAsync(string competitionUrl, CancellationToken cancellationToken)
    {
        var first = await htmlClient.FetchAsync(competitionUrl, cancellationToken);

        var rencontresByExtRencontreId = new Dictionary<string, FfhbRencontre>();
        for (var journee = 1; journee <= first.JourneeCount; journee++)
        {
            var journeeUrl = FfhbUrls.BuildJourneeUrl(competitionUrl, first.ExtPouleId, journee);
            var payload = await htmlClient.FetchAsync(journeeUrl, cancellationToken);
            foreach (var rencontre in payload.Rencontres)
            {
                rencontresByExtRencontreId[rencontre.ExtRencontreId] = rencontre;
            }
        }

        return rencontresByExtRencontreId.Values.ToList();
    }
}

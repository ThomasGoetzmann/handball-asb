using HandballAsb.Scraper.Ffhb;
using HandballAsb.Scraper.Matching;
using HandballAsb.Scraper.Models;
using HandballAsb.Scraper.Repositories;

namespace HandballAsb.Scraper;

/// <summary>
/// Orchestre un run complet (spec §6.3) : pour chaque `competition`, iCal en primaire (spec §6.1)
/// pour les Matchs déjà datés (date, salle complète), repli HTML pour découvrir la liste complète,
/// y compris les Matchs pas encore datés, puis upsert par `ext_match_id`.
///
/// Par simplicité, ce run rejoue le scraping HTML complet (22 journées) à chaque exécution plutôt
/// que de suivre la cadence différenciée suggérée par research §5.2 (iCal quotidien, HTML mensuel) :
/// le volume reste faible pour un run par jour (spec §6.2), et ça garantit qu'un Match nouvellement
/// daté ou un changement de journée est toujours vu au run suivant, sans état à faire persister
/// entre deux runs.
/// </summary>
public sealed class ScraperRunner(
    ICompetitionRepository competitionRepository,
    IFfhbHtmlClient htmlClient,
    IFfhbIcsClient icsClient,
    IMatchRepository matchRepository,
    IScraperRunRepository scraperRunRepository,
    ScraperOptions options,
    TimeSpan? requestSpacing = null)
{
    // Research §5.3 : espacer les requêtes de scraping HTML plutôt que solliciter le CDN FFHB en
    // rafale (22 requêtes/compétition/run).
    private readonly TimeSpan _requestSpacing = requestSpacing ?? TimeSpan.FromSeconds(1);

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        var competitions = await competitionRepository.GetAllAsync(cancellationToken);
        var totalUpserted = 0;
        var anyFailure = false;
        foreach (var competition in competitions)
        {
            if (competition.FfhbUrl is null)
            {
                Console.Error.WriteLine($"Compétition « {competition.Label} » sans ffhb_url, ignorée.");
                continue;
            }

            try
            {
                totalUpserted += await ScrapeCompetitionAsync(competition, cancellationToken);
            }
            catch (Exception ex)
            {
                // Une compétition en échec ne doit pas empêcher le scraping des autres.
                anyFailure = true;
                Console.Error.WriteLine($"Échec du scraping de « {competition.Label} » ({competition.FfhbUrl}) : {ex.Message}");
            }
        }

        // Une Compétition sans ffhb_url (ignorée ci-dessus) ne compte pas comme un échec : c'est
        // une config manquante assumée, pas un aléa de scraping (issue #120).
        await scraperRunRepository.RecordAsync(!anyFailure, totalUpserted, cancellationToken);
    }

    private async Task<int> ScrapeCompetitionAsync(CompetitionRow competition, CancellationToken cancellationToken)
    {
        var icsEventsByExtRencontreId = await FetchIcsEventsAsync(competition, cancellationToken);
        var (rencontres, journees) = await FetchAllRencontresAsync(competition, cancellationToken);

        // IsClubTeam ne filtre que par nom de club (research §5.5), pas par Compétition : suffisant
        // en v1, où chaque poule (SM1, SM2) n'oppose jamais deux équipes du même club l'une à
        // l'autre. Une Coupe qui y exposerait un tel derby n'est pas couverte — à corriger à la
        // main via un Rdv manuel (spec §3.2) le cas échéant.
        var scrapedMatches = MatchMapper.Map(options.ClubName, rencontres, icsEventsByExtRencontreId, journees);
        if (scrapedMatches.Count == 0)
        {
            // Rupture de schéma probable (aucun match du club sur aucune journée) plutôt qu'une
            // vraie absence de calendrier — voir research §5.3 : ne jamais écrire de données vides.
            throw new FfhbScrapingException($"Aucun Match trouvé pour « {competition.Label} ».");
        }

        // Le client Postgrest sérialise toujours la PK `id` sur un Upsert (même marquée
        // `shouldInsert: false`, qui ne joue que sur un Insert simple) : sans ceci, chaque Match
        // nouvellement construit partirait avec `id` à sa valeur par défaut (Guid.Empty), et deux
        // Matchs du même lot entreraient en conflit sur `match_pkey` avant même que la résolution
        // par `ext_match_id` n'intervienne. On réutilise donc l'`id` existant pour un Match déjà
        // connu, un nouveau uniquement pour un `ext_match_id` inédit.
        var existingByExtMatchId = await matchRepository.GetExistingByExtMatchIdAsync(
            scrapedMatches.Select(m => m.ExtMatchId).ToList(), cancellationToken);

        var rows = scrapedMatches
            .Select(match => new MatchRow
            {
                Id = existingByExtMatchId.TryGetValue(match.ExtMatchId, out var existing) ? existing.Id : Guid.NewGuid(),
                TeamId = competition.TeamId,
                CompetitionId = competition.Id,
                StartsAt = match.StartsAt?.UtcDateTime,
                Opponent = match.Opponent,
                IsHome = match.IsHome,
                Location = match.Location,
                LocationLat = match.Lat,
                LocationLon = match.Lon,
                ExtMatchId = match.ExtMatchId,
                JourneeNumero = match.JourneeNumero,
                EstimatedWindowStart = match.EstimatedWindowStart,
                EstimatedWindowEnd = match.EstimatedWindowEnd,
                Source = "ffhb_scraping",
            })
            .ToList();

        // Spec §3.2 : un Rdv manuel (ici, un Match scrapé dont l'Entraîneur/Admin a corrigé la
        // date à la main, ex. report tardif pas encore propagé côté FFHB) n'est jamais écrasé par
        // une resynchronisation auto/scraping — repéré par `source = 'manual'` en base.
        var lockedExtMatchIds = existingByExtMatchId
            .Where(kv => kv.Value.Source == "manual")
            .Select(kv => kv.Key)
            .ToHashSet();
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
        return rowsToUpsert.Count;
    }

    /// <summary>
    /// Un Match qui n'existe que dans le flux iCal (ex. un match à rejouer via `rematchDispo`,
    /// research §2.5, pas encore répercuté côté HTML) n'est pas découvert ici : la liste des
    /// adversaires/journées vient du HTML (<see cref="FetchAllRencontresAsync"/>), l'iCal ne fait
    /// qu'enrichir. Cas rare, couvert par le Rdv manuel (spec §3.2) le temps que le HTML rattrape.
    /// </summary>
    private async Task<Dictionary<string, FfhbIcsEvent>> FetchIcsEventsAsync(CompetitionRow competition, CancellationToken cancellationToken)
    {
        try
        {
            var extCompetitionId = FfhbUrls.ExtractCompetitionId(competition.FfhbUrl!);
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
    /// Itère les journées de la ou des poules où joue le club pour obtenir la liste complète des
    /// Matchs, y compris ceux pas encore datés (research §5.2-A). Une page de Compétition FFHB
    /// expose en pratique systématiquement plusieurs poules géographiques (2 pour SM1, 3 pour SM2,
    /// 7 pour -13, observé le 2026-09-06) même quand le club n'en joue qu'une seule ; -11 est le
    /// seul cas où le club en joue 2 (issue #157). Itérer les journées de *toutes* les poules de la
    /// page enverrait donc jusqu'à 7× plus de requêtes que nécessaire au CDN FFHB (research §5.3) —
    /// <see cref="SelectClubPoulesAsync"/> restreint la liste à la ou aux poules du club via
    /// `competitions---calendar-button`, qui liste les équipes de toutes les poules en un appel.
    /// Une journée en échec (aléa réseau) est journalisée et sautée plutôt que de faire échouer
    /// toute la Compétition — y compris l'enrichissement iCal déjà obtenu.
    /// </summary>
    private async Task<(IReadOnlyList<FfhbRencontre> Rencontres, IReadOnlyList<FfhbJournee> Journees)> FetchAllRencontresAsync(
        CompetitionRow competition, CancellationToken cancellationToken)
    {
        var competitionUrl = competition.FfhbUrl!;
        var allPoules = await htmlClient.FetchPoulesAsync(competitionUrl, cancellationToken);
        var poules = allPoules.Count <= 1
            ? allPoules
            : await SelectClubPoulesAsync(competitionUrl, allPoules, cancellationToken);

        var rencontresByExtRencontreId = new Dictionary<string, FfhbRencontre>();
        // Les journées de deux poules d'une même Compétition partagent le même numéro/fenêtre
        // (même phase FFHB) : ne garder qu'une occurrence par numéro plutôt que de faire échouer un
        // ToDictionary sur un doublon.
        var journeeByNumero = new Dictionary<int, FfhbJournee>();
        var totalJournees = poules.Sum(p => p.JourneeCount);
        var failedJournees = 0;
        var processedJournees = 0;
        foreach (var poule in poules)
        {
            foreach (var journee in poule.Journees)
            {
                journeeByNumero.TryAdd(journee.Numero, journee);
            }

            for (var journeeNumero = 1; journeeNumero <= poule.JourneeCount; journeeNumero++)
            {
                processedJournees++;
                var journeeUrl = FfhbUrls.BuildJourneeUrl(competitionUrl, poule.ExtPouleId, journeeNumero);
                try
                {
                    var payload = await htmlClient.FetchAsync(journeeUrl, cancellationToken);
                    foreach (var rencontre in payload.Rencontres)
                    {
                        rencontresByExtRencontreId[rencontre.ExtRencontreId] = rencontre;
                    }
                }
                catch (Exception ex)
                {
                    failedJournees++;
                    Console.Error.WriteLine(
                        $"Journée {journeeNumero} (poule {poule.ExtPouleId}) indisponible pour « {competition.Label} » : {ex.Message}");
                }

                if (processedJournees < totalJournees)
                {
                    await Task.Delay(_requestSpacing, cancellationToken);
                }
            }
        }

        if (totalJournees > 0 && failedJournees == totalJournees)
        {
            // Toutes les journées ont échoué : probablement une panne réseau/FFHB, pas une vraie
            // absence de Match — à distinguer du garde-fou « aucun Match trouvé » de l'appelant.
            throw new FfhbScrapingException($"Les {totalJournees} journée(s) de « {competition.Label} » ont toutes échoué.");
        }

        return (rencontresByExtRencontreId.Values.ToList(), journeeByNumero.Values.ToList());
    }

    /// <summary>
    /// Restreint <paramref name="allPoules"/> à celle(s) où joue le club, via les équipes de
    /// `competitions---calendar-button` (qui couvrent toutes les poules de la page en un appel,
    /// contrairement à `competitions---poule-selector`). Ne renvoie rien (liste vide) si le club
    /// n'apparaît dans aucune équipe — cas anormal laissé au garde-fou « aucun Match trouvé » de
    /// l'appelant plutôt que dupliqué ici.
    /// </summary>
    private async Task<IReadOnlyList<FfhbPoule>> SelectClubPoulesAsync(
        string competitionUrl, IReadOnlyList<FfhbPoule> allPoules, CancellationToken cancellationToken)
    {
        var equipes = await htmlClient.FetchEquipesAsync(competitionUrl, cancellationToken);
        var clubPouleIds = equipes
            .Where(equipe => MatchMapper.IsClubTeam(equipe.Libelle, options.ClubName))
            .Select(equipe => equipe.PouleId)
            .ToHashSet();
        return allPoules.Where(poule => clubPouleIds.Contains(poule.Id)).ToList();
    }
}

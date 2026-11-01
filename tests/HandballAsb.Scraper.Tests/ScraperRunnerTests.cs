using HandballAsb.Scraper.Ffhb;
using HandballAsb.Scraper.Models;
using HandballAsb.Scraper.Repositories;

namespace HandballAsb.Scraper.Tests;

public class ScraperRunnerTests
{
    [Fact]
    public async Task RunAsync_merges_rencontres_across_all_journees_and_upserts_them()
    {
        // Arrange
        var (competition, htmlClient) = SingleCompetitionWithTwoJournees(
            "SM1", Rencontre("A1", "VOSGES DU NORD SM1", "BETSCHDORF SM1"), Rencontre("A2", "BETSCHDORF SM1", "HBC RHENAN SM2"));
        var matchRepository = new FakeMatchRepository();
        var runner = CreateRunner(competition, htmlClient, new FakeIcsClient([]), matchRepository);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(["A1", "A2"], matchRepository.Upserted.Select(m => m.ExtMatchId).OrderBy(id => id));
    }

    [Fact]
    public async Task RunAsync_never_overwrites_a_match_manually_locked_in_the_database()
    {
        // Arrange — issue #7 : un Rdv manuel n'est jamais écrasé par une resynchronisation
        // scraping, ex. une date corrigée par l'Entraîneur avant que le report soit propagé côté
        // FFHB.
        var (competition, htmlClient) = SingleCompetitionWithTwoJournees(
            "SM1", Rencontre("A1", "VOSGES DU NORD SM1", "BETSCHDORF SM1"), Rencontre("A2", "BETSCHDORF SM1", "HBC RHENAN SM2"));
        var matchRepository = new FakeMatchRepository(
            existing: new Dictionary<string, ExistingMatch> { ["A1"] = new(Guid.NewGuid(), MatchSource.Manual) });
        var runner = CreateRunner(competition, htmlClient, new FakeIcsClient([]), matchRepository);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("A2", Assert.Single(matchRepository.Upserted).ExtMatchId);
    }

    [Fact]
    public async Task RunAsync_never_overwrites_an_ffhb_match_modified_manually()
    {
        // Arrange — issue #207 : un Match FFHB modifié n'est plus jamais mis à jour par la synchro.
        var (competition, htmlClient) = SingleCompetitionWithTwoJournees(
            "SM1", Rencontre("A1", "VOSGES DU NORD SM1", "BETSCHDORF SM1"), Rencontre("A2", "BETSCHDORF SM1", "HBC RHENAN SM2"));
        var matchRepository = new FakeMatchRepository(
            existing: new Dictionary<string, ExistingMatch> { ["A1"] = new(Guid.NewGuid(), MatchSource.FfhbModifiedManually) });
        var runner = CreateRunner(competition, htmlClient, new FakeIcsClient([]), matchRepository);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("A2", Assert.Single(matchRepository.Upserted).ExtMatchId);
    }

    [Fact]
    public async Task RunAsync_reuses_the_existing_id_of_an_already_known_match_instead_of_a_new_one()
    {
        // Arrange — Postgrest sérialise toujours la PK `id` sur un Upsert : un Match déjà connu doit
        // repartir avec son `id` existant, pas un nouveau, sous peine de lui faire changer de PK à
        // chaque scraping (et casser les `response.match_id` qui le référencent).
        var (competition, htmlClient) = SingleCompetitionWithOneJournee("SM1", Rencontre("A1", "VOSGES DU NORD SM1", "BETSCHDORF SM1"));
        var existingId = Guid.NewGuid();
        var matchRepository = new FakeMatchRepository(
            existing: new Dictionary<string, ExistingMatch> { ["A1"] = new(existingId, MatchSource.FfhbScraping) });
        var runner = CreateRunner(competition, htmlClient, new FakeIcsClient([]), matchRepository);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(existingId, Assert.Single(matchRepository.Upserted).Id);
    }

    [Fact]
    public async Task RunAsync_gives_each_newly_discovered_match_its_own_distinct_id()
    {
        // Arrange — un Match jamais vu ne doit pas partir avec l'`id` par défaut (Guid.Empty) :
        // deux Matchs du même lot entreraient sinon en conflit sur `match_pkey` avant même que la
        // résolution par `ext_match_id` n'intervienne.
        var (competition, htmlClient) = SingleCompetitionWithTwoJournees(
            "SM1", Rencontre("A1", "VOSGES DU NORD SM1", "BETSCHDORF SM1"), Rencontre("A2", "BETSCHDORF SM1", "HBC RHENAN SM2"));
        var matchRepository = new FakeMatchRepository();
        var runner = CreateRunner(competition, htmlClient, new FakeIcsClient([]), matchRepository);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(2, matchRepository.Upserted.Select(m => m.Id).Distinct().Count());
        Assert.DoesNotContain(Guid.Empty, matchRepository.Upserted.Select(m => m.Id));
    }

    [Fact]
    public async Task RunAsync_enriches_matching_rencontre_with_ics_start_and_location()
    {
        // Arrange
        var (competition, htmlClient) = SingleCompetitionWithOneJournee("SM1", Rencontre("A1", "VOSGES DU NORD SM1", "BETSCHDORF SM1"));
        var icsStart = new DateTimeOffset(2026, 9, 12, 18, 0, 0, TimeSpan.Zero);
        var icsClient = new FakeIcsClient([new FfhbIcsEvent("A1", icsStart, "GYMNASE DE MONTROUGE")]);
        var matchRepository = new FakeMatchRepository();
        var runner = CreateRunner(competition, htmlClient, icsClient, matchRepository);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(icsStart.UtcDateTime, matchRepository.Upserted.Single().StartsAt),
            () => Assert.Equal("GYMNASE DE MONTROUGE", matchRepository.Upserted.Single().Location));
    }

    [Fact]
    public async Task RunAsync_enriches_matching_rencontre_with_ics_lat_and_lon()
    {
        // Arrange
        var (competition, htmlClient) = SingleCompetitionWithOneJournee("SM1", Rencontre("A1", "VOSGES DU NORD SM1", "BETSCHDORF SM1"));
        var icsClient = new FakeIcsClient([new FfhbIcsEvent("A1", DateTimeOffset.UtcNow, "GYMNASE DE MONTROUGE", Lat: 48.95668, Lon: 7.63605)]);
        var matchRepository = new FakeMatchRepository();
        var runner = CreateRunner(competition, htmlClient, icsClient, matchRepository);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(48.95668, matchRepository.Upserted.Single().LocationLat),
            () => Assert.Equal(7.63605, matchRepository.Upserted.Single().LocationLon));
    }

    [Fact]
    public async Task RunAsync_upserts_matches_with_source_ffhb_scraping()
    {
        // Arrange
        var (competition, htmlClient) = SingleCompetitionWithOneJournee("SM1", Rencontre("A1", "VOSGES DU NORD SM1", "BETSCHDORF SM1"));
        var matchRepository = new FakeMatchRepository();
        var runner = CreateRunner(competition, htmlClient, new FakeIcsClient([]), matchRepository);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(MatchSource.FfhbScraping, Assert.Single(matchRepository.Upserted).Source);
    }

    [Fact]
    public async Task RunAsync_upserts_journee_numero_and_estimated_window_from_the_competition_journees()
    {
        // Arrange — issue #158 : `poule.journees` (lu sur la page racine de la compétition) porte
        // la fenêtre de dates de la Journée du Match, y compris pas encore daté.
        var competition = new CompetitionRow { TeamId = Guid.NewGuid(), FfhbUrl = "https://x/comp-32548/", Label = "SM1" };
        var journees = new List<FfhbJournee> { new(1, new DateTime(2026, 9, 11), new DateTime(2026, 9, 13)) };
        var htmlClient = new FakeHtmlClient(new Dictionary<string, RencontreListPayload>
        {
            ["https://x/comp-32548/"] = new("191123", 1, journees, []),
            ["https://x/comp-32548/poule-191123/journee-1/"] =
                new("191123", 1, journees, [Rencontre("A1", "VOSGES DU NORD SM1", "BETSCHDORF SM1", journeeNumero: 1)]),
        });
        var matchRepository = new FakeMatchRepository();
        var runner = CreateRunner(competition, htmlClient, new FakeIcsClient([]), matchRepository);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        var upserted = Assert.Single(matchRepository.Upserted);
        Assert.Multiple(
            () => Assert.Equal(1, upserted.JourneeNumero),
            () => Assert.Equal(new DateTime(2026, 9, 11), upserted.EstimatedWindowStart),
            () => Assert.Equal(new DateTime(2026, 9, 13), upserted.EstimatedWindowEnd));
    }

    [Fact]
    public async Task RunAsync_merges_rencontres_across_two_poules_of_the_same_competition_without_duplicates()
    {
        // Arrange — issue #157 : la Compétition -11 aligne 2 squads du club (M1/M2) dans 2 poules
        // différentes de la même page FFHB (`competitions---poule-selector`, pas un simple
        // `poule` unique comme SM1/SM2/-13).
        var competition = new CompetitionRow { TeamId = Guid.NewGuid(), FfhbUrl = "https://x/comp-32660/", Label = "-11" };
        var pouleHaute = new FfhbPoule("239662", "191672", 1, [new FfhbJournee(1, new DateTime(2026, 9, 25), new DateTime(2026, 9, 27))]);
        var pouleBasse = new FfhbPoule("239666", "191678", 1, [new FfhbJournee(1, new DateTime(2026, 9, 25), new DateTime(2026, 9, 27))]);
        var htmlClient = new FakeHtmlClient(
            new Dictionary<string, RencontreListPayload>
            {
                ["https://x/comp-32660/poule-191672/journee-1/"] =
                    new("191672", 1, [], [Rencontre("M1-1", "HOCHFELDEN DETTWILLER -11M1", "BETSCHDORF -11M1")]),
                ["https://x/comp-32660/poule-191678/journee-1/"] =
                    new("191678", 1, [], [Rencontre("M2-1", "BETSCHDORF -11M2", "BISCHWILLER -11M2")]),
            },
            poulesByUrl: new Dictionary<string, IReadOnlyList<FfhbPoule>> { ["https://x/comp-32660/"] = [pouleHaute, pouleBasse] },
            equipesByUrl: new Dictionary<string, IReadOnlyList<FfhbEquipe>>
            {
                ["https://x/comp-32660/"] =
                [
                    new FfhbEquipe("BETSCHDORF -11M1", "239662"),
                    new FfhbEquipe("HOCHFELDEN DETTWILLER -11M1", "239662"),
                    new FfhbEquipe("BETSCHDORF -11M2", "239666"),
                    new FfhbEquipe("BISCHWILLER -11M2", "239666"),
                ],
            });
        var matchRepository = new FakeMatchRepository();
        var runner = CreateRunner(competition, htmlClient, new FakeIcsClient([]), matchRepository);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(["M1-1", "M2-1"], matchRepository.Upserted.Select(m => m.ExtMatchId).OrderBy(id => id));
    }

    [Fact]
    public async Task RunAsync_only_fetches_journees_of_the_poule_the_club_actually_plays_in()
    {
        // Arrange — cas réel SM1 (research scraping-ffhb.md, addendum #157) : la page de
        // Compétition a 2 poules géographiques mais le club n'en joue qu'une seule. Itérer les
        // journées de l'autre poule (non stubée ici) violerait la sobriété de requêtage attendue
        // (research §5.3) : si le scraper la requêtait quand même, le test échouerait.
        var competition = new CompetitionRow { TeamId = Guid.NewGuid(), FfhbUrl = "https://x/comp-32548/", Label = "SM1" };
        var pouleA = new FfhbPoule("239395", "191123", 1, [new FfhbJournee(1, new DateTime(2026, 9, 11), new DateTime(2026, 9, 13))]);
        var pouleB = new FfhbPoule("239396", "191124", 1, [new FfhbJournee(1, new DateTime(2026, 9, 11), new DateTime(2026, 9, 13))]);
        var htmlClient = new FakeHtmlClient(
            new Dictionary<string, RencontreListPayload>
            {
                ["https://x/comp-32548/poule-191123/journee-1/"] =
                    new("191123", 1, [], [Rencontre("A1", "VOSGES DU NORD SM1", "BETSCHDORF SM1")]),
                // Pas d'entrée pour poule-191124/journee-1 : si elle est quand même requêtée,
                // FakeHtmlClient lève une exception, journalisée comme journée en échec.
            },
            poulesByUrl: new Dictionary<string, IReadOnlyList<FfhbPoule>> { ["https://x/comp-32548/"] = [pouleA, pouleB] },
            equipesByUrl: new Dictionary<string, IReadOnlyList<FfhbEquipe>>
            {
                ["https://x/comp-32548/"] =
                [
                    new FfhbEquipe("BETSCHDORF SM1", "239395"),
                    new FfhbEquipe("VOSGES DU NORD SM1", "239395"),
                    new FfhbEquipe("UN AUTRE CLUB SM1", "239396"),
                ],
            });
        var matchRepository = new FakeMatchRepository();
        var runner = CreateRunner(competition, htmlClient, new FakeIcsClient([]), matchRepository);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.DoesNotContain("https://x/comp-32548/poule-191124/journee-1/", htmlClient.FetchedJourneeUrls);
    }

    [Fact]
    public async Task RunAsync_skips_competition_without_ffhb_url_but_still_processes_others()
    {
        // Arrange
        var withoutUrl = new CompetitionRow { TeamId = Guid.NewGuid(), FfhbUrl = null, Label = "Coupe (pas encore configurée)" };
        var (withUrl, htmlClient) = SingleCompetitionWithOneJournee("SM1", Rencontre("A1", "VOSGES DU NORD SM1", "BETSCHDORF SM1"));
        var matchRepository = new FakeMatchRepository();
        var runner = new ScraperRunner(
            new FakeCompetitionRepository([withoutUrl, withUrl]), htmlClient, new FakeIcsClient([]), matchRepository,
            new FakeScraperRunRepository(), ScraperOptions.Betschdorf, TimeSpan.Zero);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("A1", Assert.Single(matchRepository.Upserted).ExtMatchId);
    }

    [Fact]
    public async Task RunAsync_continues_with_next_competition_when_one_fails_entirely()
    {
        // Arrange
        var failing = new CompetitionRow { TeamId = Guid.NewGuid(), FfhbUrl = "https://x/failing/", Label = "SM1" };
        var (working, htmlClientForWorking) = SingleCompetitionWithOneJournee("SM2", Rencontre("A1", "VOSGES DU NORD SM1", "BETSCHDORF SM1"));
        // Fusionne les deux clients : https://x/failing/ reste non stubée, donc en échec.
        var htmlClient = new FakeHtmlClient(htmlClientForWorking.PayloadsByUrl);
        var matchRepository = new FakeMatchRepository();
        var runner = CreateRunner([failing, working], htmlClient, new FakeIcsClient([]), matchRepository);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("A1", Assert.Single(matchRepository.Upserted).ExtMatchId);
    }

    [Fact]
    public async Task RunAsync_still_collects_other_journees_when_one_journee_fails()
    {
        // Arrange — une journée en échec (aléa réseau) ne doit pas priver les autres de mise à jour.
        var competition = new CompetitionRow { TeamId = Guid.NewGuid(), FfhbUrl = "https://x/comp-32548/", Label = "SM1" };
        var htmlClient = new FakeHtmlClient(new Dictionary<string, RencontreListPayload>
        {
            ["https://x/comp-32548/"] = new("191123", 2, [], []),
            ["https://x/comp-32548/poule-191123/journee-1/"] = new("191123", 2, [], [Rencontre("A1", "VOSGES DU NORD SM1", "BETSCHDORF SM1")]),
            // Pas d'entrée pour journee-2 : FakeHtmlClient y lève une exception.
        });
        var matchRepository = new FakeMatchRepository();
        var runner = CreateRunner(competition, htmlClient, new FakeIcsClient([]), matchRepository);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("A1", Assert.Single(matchRepository.Upserted).ExtMatchId);
    }

    [Fact]
    public async Task RunAsync_does_not_upsert_anything_when_every_journee_fails()
    {
        // Arrange — panne réseau/FFHB totale : à distinguer d'une vraie absence de Match (guard
        // « aucun Match trouvé »), mais dans les deux cas rien ne doit être écrit.
        var competition = new CompetitionRow { TeamId = Guid.NewGuid(), FfhbUrl = "https://x/comp-32548/", Label = "SM1" };
        var htmlClient = new FakeHtmlClient(new Dictionary<string, RencontreListPayload>
        {
            ["https://x/comp-32548/"] = new("191123", 2, [], []),
            // Aucune journée stubée : les deux échouent.
        });
        var matchRepository = new FakeMatchRepository();
        var runner = CreateRunner(competition, htmlClient, new FakeIcsClient([]), matchRepository);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(matchRepository.Upserted);
    }

    [Fact]
    public async Task RunAsync_does_not_upsert_when_no_match_involves_the_club_on_any_journee()
    {
        // Arrange — rupture de schéma probable (research §5.3) : ne jamais écrire de données vides.
        var (competition, htmlClient) = SingleCompetitionWithOneJournee("SM1");
        var matchRepository = new FakeMatchRepository();
        var runner = CreateRunner(competition, htmlClient, new FakeIcsClient([]), matchRepository);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(matchRepository.Upserted);
    }

    [Fact]
    public async Task RunAsync_falls_back_to_html_scraping_when_ics_fetch_fails()
    {
        // Arrange
        var (competition, htmlClient) = SingleCompetitionWithOneJournee("SM1", Rencontre("A1", "VOSGES DU NORD SM1", "BETSCHDORF SM1"));
        var matchRepository = new FakeMatchRepository();
        var runner = CreateRunner(competition, htmlClient, new ThrowingIcsClient(), matchRepository);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("A1", Assert.Single(matchRepository.Upserted).ExtMatchId);
    }

    [Fact]
    public async Task RunAsync_records_a_successful_run_with_the_total_upserted_match_count()
    {
        // Arrange — deux Compétitions, chacune avec un Match : le compte total doit les cumuler.
        var (competitionA, htmlClientA) = SingleCompetitionWithOneJournee("SM1", Rencontre("A1", "VOSGES DU NORD SM1", "BETSCHDORF SM1"));
        var competitionB = new CompetitionRow { TeamId = Guid.NewGuid(), FfhbUrl = "https://x/comp-99999/", Label = "SM2" };
        var htmlClient = new FakeHtmlClient(new Dictionary<string, RencontreListPayload>(htmlClientA.PayloadsByUrl)
        {
            ["https://x/comp-99999/"] = new("999", 1, [], []),
            ["https://x/comp-99999/poule-999/journee-1/"] = new("999", 1, [], [Rencontre("B1", "BETSCHDORF SM2", "HBC RHENAN SM2")]),
        });
        var matchRepository = new FakeMatchRepository();
        var scraperRunRepository = new FakeScraperRunRepository();
        var runner = CreateRunner([competitionA, competitionB], htmlClient, new FakeIcsClient([]), matchRepository, scraperRunRepository);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal((true, 2), scraperRunRepository.Recorded);
    }

    [Fact]
    public async Task RunAsync_records_the_run_as_failed_when_a_competition_fails_entirely()
    {
        // Arrange
        var failing = new CompetitionRow { TeamId = Guid.NewGuid(), FfhbUrl = "https://x/failing/", Label = "SM1" };
        var scraperRunRepository = new FakeScraperRunRepository();
        var runner = CreateRunner([failing], new FakeHtmlClient(new Dictionary<string, RencontreListPayload>()),
            new FakeIcsClient([]), new FakeMatchRepository(), scraperRunRepository);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal((false, 0), scraperRunRepository.Recorded);
    }

    [Fact]
    public async Task RunAsync_records_success_when_the_only_failure_is_a_competition_without_ffhb_url()
    {
        // Arrange — une Compétition sans ffhb_url est une config manquante assumée, pas un échec
        // de scraping (issue #120) : ne doit pas faire basculer le run en échec.
        var withoutUrl = new CompetitionRow { TeamId = Guid.NewGuid(), FfhbUrl = null, Label = "Coupe (pas encore configurée)" };
        var (withUrl, htmlClient) = SingleCompetitionWithOneJournee("SM1", Rencontre("A1", "VOSGES DU NORD SM1", "BETSCHDORF SM1"));
        var scraperRunRepository = new FakeScraperRunRepository();
        var runner = CreateRunner([withoutUrl, withUrl], htmlClient, new FakeIcsClient([]), new FakeMatchRepository(), scraperRunRepository);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal((true, 1), scraperRunRepository.Recorded);
    }

    [Fact]
    public async Task RunAsync_records_the_run_as_failed_when_no_match_involves_the_club_on_any_journee()
    {
        // Arrange — rupture de schéma probable (research §5.3) : le run doit être signalé en échec,
        // pas seulement n'écrire aucun Match.
        var (competition, htmlClient) = SingleCompetitionWithOneJournee("SM1");
        var scraperRunRepository = new FakeScraperRunRepository();
        var runner = CreateRunner(competition, htmlClient, new FakeIcsClient([]), new FakeMatchRepository(), scraperRunRepository);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal((false, 0), scraperRunRepository.Recorded);
    }

    [Fact]
    public async Task RunAsync_records_the_run_as_failed_when_every_journee_fails()
    {
        // Arrange
        var competition = new CompetitionRow { TeamId = Guid.NewGuid(), FfhbUrl = "https://x/comp-32548/", Label = "SM1" };
        var htmlClient = new FakeHtmlClient(new Dictionary<string, RencontreListPayload>
        {
            ["https://x/comp-32548/"] = new("191123", 2, [], []),
            // Aucune journée stubée : les deux échouent.
        });
        var scraperRunRepository = new FakeScraperRunRepository();
        var runner = CreateRunner(competition, htmlClient, new FakeIcsClient([]), new FakeMatchRepository(), scraperRunRepository);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal((false, 0), scraperRunRepository.Recorded);
    }

    [Fact]
    public async Task RunAsync_does_not_call_upsert_when_every_match_is_locked()
    {
        // Arrange
        var (competition, htmlClient) = SingleCompetitionWithOneJournee("SM1", Rencontre("A1", "VOSGES DU NORD SM1", "BETSCHDORF SM1"));
        var matchRepository = new FakeMatchRepository(
            existing: new Dictionary<string, ExistingMatch> { ["A1"] = new(Guid.NewGuid(), MatchSource.Manual) });
        var runner = CreateRunner(competition, htmlClient, new FakeIcsClient([]), matchRepository);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(0, matchRepository.UpsertCalls);
    }

    [Fact]
    public async Task RunAsync_waits_the_request_spacing_between_journees_but_not_after_the_last_one()
    {
        // Arrange — research §5.3 : espacer les requêtes. Deux poules d'une journée chacune,
        // donc un seul délai attendu (200 ms), pas un par journée.
        var spacing = TimeSpan.FromMilliseconds(200);
        var competition = new CompetitionRow { TeamId = Guid.NewGuid(), FfhbUrl = "https://x/comp-32660/", Label = "-11" };
        var pouleHaute = new FfhbPoule("239662", "191672", 1, []);
        var pouleBasse = new FfhbPoule("239666", "191678", 1, []);
        var htmlClient = new FakeHtmlClient(
            new Dictionary<string, RencontreListPayload>
            {
                ["https://x/comp-32660/poule-191672/journee-1/"] =
                    new("191672", 1, [], [Rencontre("M1-1", "HOCHFELDEN DETTWILLER -11M1", "BETSCHDORF -11M1")]),
                ["https://x/comp-32660/poule-191678/journee-1/"] =
                    new("191678", 1, [], [Rencontre("M2-1", "BETSCHDORF -11M2", "BISCHWILLER -11M2")]),
            },
            poulesByUrl: new Dictionary<string, IReadOnlyList<FfhbPoule>> { ["https://x/comp-32660/"] = [pouleHaute, pouleBasse] },
            equipesByUrl: new Dictionary<string, IReadOnlyList<FfhbEquipe>>
            {
                ["https://x/comp-32660/"] =
                [
                    new FfhbEquipe("BETSCHDORF -11M1", "239662"),
                    new FfhbEquipe("BETSCHDORF -11M2", "239666"),
                ],
            });
        var runner = CreateRunner(competition, htmlClient, new FakeIcsClient([]), new FakeMatchRepository(), requestSpacing: spacing);

        // Act
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        await runner.RunAsync(TestContext.Current.CancellationToken);
        stopwatch.Stop();

        // Assert
        Assert.InRange(stopwatch.Elapsed, TimeSpan.FromMilliseconds(150), TimeSpan.FromMilliseconds(350));
    }

    private static FfhbRencontre Rencontre(string extRencontreId, string equipe1, string equipe2, int journeeNumero = 1) =>
        new(extRencontreId, Date: null, equipe1, equipe2, journeeNumero);

    private static ScraperRunner CreateRunner(
        CompetitionRow competition, FakeHtmlClient htmlClient, IFfhbIcsClient icsClient, FakeMatchRepository matchRepository,
        FakeScraperRunRepository? scraperRunRepository = null, TimeSpan? requestSpacing = null) =>
        CreateRunner([competition], htmlClient, icsClient, matchRepository, scraperRunRepository, requestSpacing);

    // TimeSpan.Zero par défaut : aucune raison d'attendre pour de vrai entre deux requêtes dans un test.
    private static ScraperRunner CreateRunner(
        IReadOnlyList<CompetitionRow> competitions, FakeHtmlClient htmlClient, IFfhbIcsClient icsClient, FakeMatchRepository matchRepository,
        FakeScraperRunRepository? scraperRunRepository = null, TimeSpan? requestSpacing = null) =>
        new(new FakeCompetitionRepository(competitions), htmlClient, icsClient, matchRepository,
            scraperRunRepository ?? new FakeScraperRunRepository(), ScraperOptions.Betschdorf, requestSpacing ?? TimeSpan.Zero);

    /// <summary>Une compétition sur une seule journée (poule à 1 journée), pour les scénarios qui n'ont pas besoin de plus.</summary>
    private static (CompetitionRow Competition, FakeHtmlClient HtmlClient) SingleCompetitionWithOneJournee(
        string label, params FfhbRencontre[] rencontres)
    {
        var competition = new CompetitionRow { TeamId = Guid.NewGuid(), FfhbUrl = "https://x/comp-32548/", Label = label };
        var htmlClient = new FakeHtmlClient(new Dictionary<string, RencontreListPayload>
        {
            ["https://x/comp-32548/"] = new("191123", 1, [], []),
            ["https://x/comp-32548/poule-191123/journee-1/"] = new("191123", 1, [], rencontres),
        });
        return (competition, htmlClient);
    }

    private static (CompetitionRow Competition, FakeHtmlClient HtmlClient) SingleCompetitionWithTwoJournees(
        string label, FfhbRencontre journee1Rencontre, FfhbRencontre journee2Rencontre)
    {
        var competition = new CompetitionRow { TeamId = Guid.NewGuid(), FfhbUrl = "https://x/comp-32548/", Label = label };
        var htmlClient = new FakeHtmlClient(new Dictionary<string, RencontreListPayload>
        {
            ["https://x/comp-32548/"] = new("191123", 2, [], []),
            ["https://x/comp-32548/poule-191123/journee-1/"] = new("191123", 2, [], [journee1Rencontre]),
            ["https://x/comp-32548/poule-191123/journee-2/"] = new("191123", 2, [], [journee2Rencontre]),
        });
        return (competition, htmlClient);
    }

    private sealed class FakeCompetitionRepository(IReadOnlyList<CompetitionRow> competitions) : ICompetitionRepository
    {
        public Task<IReadOnlyList<CompetitionRow>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(competitions);
    }

    private sealed class FakeHtmlClient(
        IReadOnlyDictionary<string, RencontreListPayload> payloadsByUrl,
        IReadOnlyDictionary<string, IReadOnlyList<FfhbPoule>>? poulesByUrl = null,
        IReadOnlyDictionary<string, IReadOnlyList<FfhbEquipe>>? equipesByUrl = null) : IFfhbHtmlClient
    {
        public IReadOnlyDictionary<string, RencontreListPayload> PayloadsByUrl => payloadsByUrl;

        // Sert à vérifier qu'une poule hors club (issue #157) n'est jamais requêtée journée par
        // journée — voir RunAsync_only_fetches_journees_of_the_poule_the_club_actually_plays_in.
        public List<string> FetchedJourneeUrls { get; } = [];

        public Task<RencontreListPayload> FetchAsync(string url, CancellationToken cancellationToken = default)
        {
            FetchedJourneeUrls.Add(url);
            return payloadsByUrl.TryGetValue(url, out var payload)
                ? Task.FromResult(payload)
                : throw new FfhbScrapingException($"URL non stubée dans le test : {url}");
        }

        // Par défaut (poulesByUrl absent), dérive une poule unique du payload rencontre-list de
        // l'URL racine — suffisant pour les scénarios à poule unique (SM1, SM2, -13) qui ne stubent
        // que `payloadsByUrl`. Dans ce cas, ScraperRunner ne filtre pas par club (une seule poule
        // trouvée) et n'appelle donc jamais FetchEquipesAsync.
        public Task<IReadOnlyList<FfhbPoule>> FetchPoulesAsync(string url, CancellationToken cancellationToken = default)
        {
            if (poulesByUrl is not null)
            {
                return poulesByUrl.TryGetValue(url, out var poules)
                    ? Task.FromResult(poules)
                    : throw new FfhbScrapingException($"URL non stubée dans le test : {url}");
            }

            var payload = payloadsByUrl.TryGetValue(url, out var p)
                ? p
                : throw new FfhbScrapingException($"URL non stubée dans le test : {url}");
            IReadOnlyList<FfhbPoule> single = [new FfhbPoule(payload.ExtPouleId, payload.ExtPouleId, payload.JourneeCount, payload.Journees)];
            return Task.FromResult(single);
        }

        public Task<IReadOnlyList<FfhbEquipe>> FetchEquipesAsync(string url, CancellationToken cancellationToken = default) =>
            equipesByUrl is not null && equipesByUrl.TryGetValue(url, out var equipes)
                ? Task.FromResult(equipes)
                : throw new FfhbScrapingException($"URL non stubée dans le test (equipes) : {url}");
    }

    private sealed class FakeIcsClient(IReadOnlyList<FfhbIcsEvent> events) : IFfhbIcsClient
    {
        public Task<IReadOnlyList<FfhbIcsEvent>> FetchAsync(string url, CancellationToken cancellationToken = default) =>
            Task.FromResult(events);
    }

    private sealed class ThrowingIcsClient : IFfhbIcsClient
    {
        public Task<IReadOnlyList<FfhbIcsEvent>> FetchAsync(string url, CancellationToken cancellationToken = default) =>
            throw new HttpRequestException("indisponible");
    }

    private sealed class FakeMatchRepository(IReadOnlyDictionary<string, ExistingMatch>? existing = null) : IMatchRepository
    {
        public List<MatchRow> Upserted { get; } = [];

        public int UpsertCalls { get; private set; }

        public Task<IReadOnlyDictionary<string, ExistingMatch>> GetExistingByExtMatchIdAsync(
            IReadOnlyCollection<string> extMatchIds, CancellationToken cancellationToken = default)
        {
            var known = existing ?? new Dictionary<string, ExistingMatch>();
            IReadOnlyDictionary<string, ExistingMatch> matched = extMatchIds
                .Where(known.ContainsKey)
                .ToDictionary(id => id, id => known[id]);
            return Task.FromResult(matched);
        }

        public Task UpsertAsync(IReadOnlyList<MatchRow> matches, CancellationToken cancellationToken = default)
        {
            UpsertCalls++;
            Upserted.AddRange(matches);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeScraperRunRepository : IScraperRunRepository
    {
        public (bool Success, int MatchCount)? Recorded { get; private set; }

        public Task RecordAsync(bool success, int matchCount, CancellationToken cancellationToken = default)
        {
            Recorded = (success, matchCount);
            return Task.CompletedTask;
        }
    }
}

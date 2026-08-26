using HandballAsb.Scraper;
using HandballAsb.Scraper.Ffhb;
using HandballAsb.Scraper.Models;
using HandballAsb.Scraper.Repositories;

namespace HandballAsb.Scraper.Tests;

public class ScraperRunnerTests
{
    private static readonly ScraperOptions Options = new(ClubName: "BETSCHDORF", ExtStructureId: "1393");

    [Fact]
    public async Task RunAsync_merges_rencontres_across_all_journees_and_upserts_them()
    {
        // Arrange
        var competition = new CompetitionRow { TeamId = Guid.NewGuid(), FfhbUrl = "https://x/comp-32548/", Label = "SM1" };
        var htmlClient = new FakeHtmlClient(new Dictionary<string, RencontreListPayload>
        {
            ["https://x/comp-32548/"] = new("191123", JourneeCount: 2, Rencontres: []),
            ["https://x/comp-32548/poule-191123/journee-1/"] = new("191123", 2, [Rencontre("A1", "VOSGES DU NORD SM1", "BETSCHDORF SM1")]),
            ["https://x/comp-32548/poule-191123/journee-2/"] = new("191123", 2, [Rencontre("A2", "BETSCHDORF SM1", "HBC RHENAN SM2")]),
        });
        var matchRepository = new FakeMatchRepository();
        var runner = new ScraperRunner(
            new FakeCompetitionRepository([competition]),
            htmlClient,
            new FakeIcsClient([]),
            matchRepository,
            Options);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(["A1", "A2"], matchRepository.Upserted.Select(m => m.ExtMatchId).OrderBy(id => id));
    }

    [Fact]
    public async Task RunAsync_never_overwrites_a_match_manually_locked_in_the_database()
    {
        // Arrange — spec §3.2 : un Rdv manuel n'est jamais écrasé par une resynchronisation scraping,
        // ex. une date corrigée par l'Entraîneur avant que le report soit propagé côté FFHB.
        var competition = new CompetitionRow { TeamId = Guid.NewGuid(), FfhbUrl = "https://x/comp-32548/", Label = "SM1" };
        var htmlClient = new FakeHtmlClient(new Dictionary<string, RencontreListPayload>
        {
            ["https://x/comp-32548/"] = new("191123", 2, []),
            ["https://x/comp-32548/poule-191123/journee-1/"] = new("191123", 2, [Rencontre("A1", "VOSGES DU NORD SM1", "BETSCHDORF SM1")]),
            ["https://x/comp-32548/poule-191123/journee-2/"] = new("191123", 2, [Rencontre("A2", "BETSCHDORF SM1", "HBC RHENAN SM2")]),
        });
        var matchRepository = new FakeMatchRepository(lockedExtMatchIds: new HashSet<string> { "A1" });
        var runner = new ScraperRunner(new FakeCompetitionRepository([competition]), htmlClient, new FakeIcsClient([]), matchRepository, Options);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("A2", Assert.Single(matchRepository.Upserted).ExtMatchId);
    }

    [Fact]
    public async Task RunAsync_enriches_matching_rencontre_with_ics_start_and_location()
    {
        // Arrange
        var competition = new CompetitionRow { TeamId = Guid.NewGuid(), FfhbUrl = "https://x/comp-32548/", Label = "SM1" };
        var htmlClient = new FakeHtmlClient(new Dictionary<string, RencontreListPayload>
        {
            ["https://x/comp-32548/"] = new("191123", 1, []),
            ["https://x/comp-32548/poule-191123/journee-1/"] = new("191123", 1, [Rencontre("A1", "VOSGES DU NORD SM1", "BETSCHDORF SM1")]),
        });
        var icsStart = new DateTimeOffset(2026, 9, 12, 18, 0, 0, TimeSpan.Zero);
        var icsClient = new FakeIcsClient([new FfhbIcsEvent("A1", icsStart, "GYMNASE DE MONTROUGE")]);
        var matchRepository = new FakeMatchRepository();
        var runner = new ScraperRunner(new FakeCompetitionRepository([competition]), htmlClient, icsClient, matchRepository, Options);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        var match = Assert.Single(matchRepository.Upserted);
        Assert.Multiple(
            () => Assert.Equal(icsStart.UtcDateTime, match.StartsAt),
            () => Assert.Equal("GYMNASE DE MONTROUGE", match.Location));
    }

    [Fact]
    public async Task RunAsync_skips_competition_without_ffhb_url_but_still_processes_others()
    {
        // Arrange
        var withoutUrl = new CompetitionRow { TeamId = Guid.NewGuid(), FfhbUrl = null, Label = "Coupe (pas encore configurée)" };
        var withUrl = new CompetitionRow { TeamId = Guid.NewGuid(), FfhbUrl = "https://x/comp-32548/", Label = "SM1" };
        var htmlClient = new FakeHtmlClient(new Dictionary<string, RencontreListPayload>
        {
            ["https://x/comp-32548/"] = new("191123", 1, []),
            ["https://x/comp-32548/poule-191123/journee-1/"] = new("191123", 1, [Rencontre("A1", "VOSGES DU NORD SM1", "BETSCHDORF SM1")]),
        });
        var matchRepository = new FakeMatchRepository();
        var runner = new ScraperRunner(new FakeCompetitionRepository([withoutUrl, withUrl]), htmlClient, new FakeIcsClient([]), matchRepository, Options);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("A1", Assert.Single(matchRepository.Upserted).ExtMatchId);
    }

    [Fact]
    public async Task RunAsync_continues_with_next_competition_when_one_fails()
    {
        // Arrange
        var failing = new CompetitionRow { TeamId = Guid.NewGuid(), FfhbUrl = "https://x/failing/", Label = "SM1" };
        var working = new CompetitionRow { TeamId = Guid.NewGuid(), FfhbUrl = "https://x/comp-32548/", Label = "SM2" };
        var htmlClient = new FakeHtmlClient(new Dictionary<string, RencontreListPayload>
        {
            // Pas d'entrée pour https://x/failing/ : FakeHtmlClient lève une exception dessus.
            ["https://x/comp-32548/"] = new("191123", 1, []),
            ["https://x/comp-32548/poule-191123/journee-1/"] = new("191123", 1, [Rencontre("A1", "VOSGES DU NORD SM1", "BETSCHDORF SM1")]),
        });
        var matchRepository = new FakeMatchRepository();
        var runner = new ScraperRunner(new FakeCompetitionRepository([failing, working]), htmlClient, new FakeIcsClient([]), matchRepository, Options);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("A1", Assert.Single(matchRepository.Upserted).ExtMatchId);
    }

    [Fact]
    public async Task RunAsync_does_not_upsert_when_no_match_involves_the_club_on_any_journee()
    {
        // Arrange — rupture de schéma probable (research §5.3) : ne jamais écrire de données vides.
        var competition = new CompetitionRow { TeamId = Guid.NewGuid(), FfhbUrl = "https://x/comp-32548/", Label = "SM1" };
        var htmlClient = new FakeHtmlClient(new Dictionary<string, RencontreListPayload>
        {
            ["https://x/comp-32548/"] = new("191123", 1, []),
            ["https://x/comp-32548/poule-191123/journee-1/"] = new("191123", 1, []),
        });
        var matchRepository = new FakeMatchRepository();
        var runner = new ScraperRunner(new FakeCompetitionRepository([competition]), htmlClient, new FakeIcsClient([]), matchRepository, Options);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(matchRepository.Upserted);
    }

    [Fact]
    public async Task RunAsync_falls_back_to_html_scraping_when_ics_fetch_fails()
    {
        // Arrange
        var competition = new CompetitionRow { TeamId = Guid.NewGuid(), FfhbUrl = "https://x/comp-32548/", Label = "SM1" };
        var htmlClient = new FakeHtmlClient(new Dictionary<string, RencontreListPayload>
        {
            ["https://x/comp-32548/"] = new("191123", 1, []),
            ["https://x/comp-32548/poule-191123/journee-1/"] = new("191123", 1, [Rencontre("A1", "VOSGES DU NORD SM1", "BETSCHDORF SM1")]),
        });
        var matchRepository = new FakeMatchRepository();
        var runner = new ScraperRunner(new FakeCompetitionRepository([competition]), htmlClient, new ThrowingIcsClient(), matchRepository, Options);

        // Act
        await runner.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("A1", Assert.Single(matchRepository.Upserted).ExtMatchId);
    }

    private static FfhbRencontre Rencontre(string extRencontreId, string equipe1, string equipe2) =>
        new(extRencontreId, Date: null, equipe1, equipe2);

    private sealed class FakeCompetitionRepository(IReadOnlyList<CompetitionRow> competitions) : ICompetitionRepository
    {
        public Task<IReadOnlyList<CompetitionRow>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(competitions);
    }

    private sealed class FakeHtmlClient(IReadOnlyDictionary<string, RencontreListPayload> payloadsByUrl) : IFfhbHtmlClient
    {
        public Task<RencontreListPayload> FetchAsync(string url, CancellationToken cancellationToken = default) =>
            payloadsByUrl.TryGetValue(url, out var payload)
                ? Task.FromResult(payload)
                : throw new FfhbScrapingException($"URL non stubée dans le test : {url}");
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

    private sealed class FakeMatchRepository(IReadOnlySet<string>? lockedExtMatchIds = null) : IMatchRepository
    {
        public List<MatchRow> Upserted { get; } = [];

        public Task<IReadOnlySet<string>> GetManuallyLockedExtMatchIdsAsync(
            IReadOnlyCollection<string> extMatchIds, CancellationToken cancellationToken = default) =>
            Task.FromResult(lockedExtMatchIds ?? (IReadOnlySet<string>)new HashSet<string>());

        public Task UpsertAsync(IReadOnlyList<MatchRow> matches, CancellationToken cancellationToken = default)
        {
            Upserted.AddRange(matches);
            return Task.CompletedTask;
        }
    }
}

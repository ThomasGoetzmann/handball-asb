using HandballAsb.Web.Administration;
using HandballAsb.Web.Caching;
using HandballAsb.Web.Members;
using HandballAsb.Web.Selection;

namespace HandballAsb.Web.Tests.EdgeFunctions;

public class EdgeFunctionClientsTests
{
    [Fact]
    public async Task SetBlockedAsync_ReponseOk_RenvoieOkEtVideLeCache()
    {
        // Arrange
        var edgeFunctions = new InMemoryEdgeFunctions();
        edgeFunctions.Replies(true, true, new SetUserBlockedResponse { Ok = true });
        var (referenceData, cache) = NewReferenceData();
        var client = new SetUserBlockedClient(edgeFunctions, referenceData);
        var userId = Guid.NewGuid();

        // Act
        var result = await client.SetBlockedAsync(userId, true);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.Ok),
            () => Assert.Equal("set-user-blocked", edgeFunctions.LastName),
            () => Assert.Equal($$"""{"userId":"{{userId}}","blocked":true}""", edgeFunctions.LastPayloadJson),
            () => Assert.True(cache.WasInvalidated()));
    }

    [Fact]
    public async Task SetBlockedAsync_RefusParLaFonction_RelaieLErreurEtVideQuandMemeLeCache()
    {
        // Arrange
        var edgeFunctions = new InMemoryEdgeFunctions();
        edgeFunctions.Replies(true, false, new SetUserBlockedResponse { Error = "Interdit" });
        var (referenceData, cache) = NewReferenceData();
        var client = new SetUserBlockedClient(edgeFunctions, referenceData);

        // Act
        var result = await client.SetBlockedAsync(Guid.NewGuid(), true);

        // Assert
        Assert.Multiple(
            () => Assert.Equal("Interdit", result.Error),
            () => Assert.True(cache.WasInvalidated()));
    }

    [Fact]
    public async Task SetBlockedAsync_FonctionInjoignable_GardeLeCacheEtRenvoieLeMessageParDefaut()
    {
        // Arrange
        var (referenceData, cache) = NewReferenceData();
        var client = new SetUserBlockedClient(new InMemoryEdgeFunctions(), referenceData);

        // Act
        var result = await client.SetBlockedAsync(Guid.NewGuid(), true);

        // Assert
        Assert.Multiple(
            () => Assert.Equal("Impossible de modifier le Blocage. Réessaie dans un instant.", result.Error),
            () => Assert.False(cache.WasInvalidated()));
    }

    [Fact]
    public async Task CreateAsync_ReponseAvecId_RenvoieLIdEtVideLeCache()
    {
        // Arrange
        var id = Guid.NewGuid();
        var edgeFunctions = new InMemoryEdgeFunctions();
        edgeFunctions.Replies(true, true, new CreateUserResponse { Id = id });
        var (referenceData, cache) = NewReferenceData();
        var client = new CreateUserClient(edgeFunctions, referenceData);

        // Act
        var result = await client.CreateAsync("a@b.c", "A B", [], [], []);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(id, result.Id),
            () => Assert.Equal("create-user", edgeFunctions.LastName),
            () => Assert.True(cache.WasInvalidated()));
    }

    [Fact]
    public async Task CreateAsync_SuccesHttpSansId_RenvoieUneErreur()
    {
        // Arrange
        var edgeFunctions = new InMemoryEdgeFunctions();
        edgeFunctions.Replies(true, true, new CreateUserResponse());
        var (referenceData, _) = NewReferenceData();
        var client = new CreateUserClient(edgeFunctions, referenceData);

        // Act
        var result = await client.CreateAsync("a@b.c", "A B", [], [], []);

        // Assert
        Assert.Multiple(
            () => Assert.Null(result.Id),
            () => Assert.Equal("Impossible de créer l'Utilisateur. Réessaie dans un instant.", result.Error));
    }

    [Fact]
    public async Task AnonymizeAsync_EnvoieLaDateAuFormatIso()
    {
        // Arrange
        var edgeFunctions = new InMemoryEdgeFunctions();
        edgeFunctions.Replies(true, true, new SeasonAnonymizationResponse { Ok = true, AnonymizedCount = 3 });
        var client = new SeasonAnonymizationClient(edgeFunctions);

        // Act
        var result = await client.AnonymizeAsync(new DateTime(2024, 9, 1));

        // Assert
        Assert.Multiple(
            () => Assert.Equal(3, result.AnonymizedCount),
            () => Assert.Equal("season-anonymization", edgeFunctions.LastName),
            () => Assert.Equal("""{"seasonStartDate":"2024-09-01"}""", edgeFunctions.LastPayloadJson));
    }

    [Fact]
    public async Task AnonymizeAsync_ReponseNonOk_RenvoieLeMessageParDefaut()
    {
        // Arrange
        var edgeFunctions = new InMemoryEdgeFunctions();
        edgeFunctions.Replies(true, true, new SeasonAnonymizationResponse());
        var client = new SeasonAnonymizationClient(edgeFunctions);

        // Act
        var result = await client.AnonymizeAsync(new DateTime(2024, 9, 1));

        // Assert
        Assert.Equal("Impossible d'anonymiser cette Saison. Réessaie dans un instant.", result.Error);
    }

    [Fact]
    public async Task TriggerAsync_ReponseOk_AppelleLaFonctionSansPayload()
    {
        // Arrange
        var edgeFunctions = new InMemoryEdgeFunctions();
        edgeFunctions.Replies(true, true, new TriggerScraperResponse { Ok = true });
        var client = new TriggerScraperClient(edgeFunctions);

        // Act
        var result = await client.TriggerAsync();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.Ok),
            () => Assert.Equal("trigger-ffhb-scraper", edgeFunctions.LastName),
            () => Assert.Null(edgeFunctions.LastPayloadJson));
    }

    [Fact]
    public async Task TriggerAsync_EchecHttp_RelaieLErreurDeLaFonction()
    {
        // Arrange
        var edgeFunctions = new InMemoryEdgeFunctions();
        edgeFunctions.Replies(true, false, new TriggerScraperResponse { Ok = true, Error = "Trop tôt" });
        var client = new TriggerScraperClient(edgeFunctions);

        // Act
        var result = await client.TriggerAsync();

        // Assert
        Assert.Multiple(
            () => Assert.False(result.Ok),
            () => Assert.Equal("Trop tôt", result.Error));
    }

    [Fact]
    public async Task NotifyAsync_ReponseAvecMessage_RenvoieLeMessage()
    {
        // Arrange
        var matchId = Guid.NewGuid();
        var edgeFunctions = new InMemoryEdgeFunctions();
        edgeFunctions.Replies(true, true, new NotifySelectionResponse { Message = "2 joueurs notifiés" });
        var client = new NotifySelectionClient(edgeFunctions);

        // Act
        var result = await client.NotifyAsync(matchId);

        // Assert
        Assert.Multiple(
            () => Assert.Equal("2 joueurs notifiés", result.Message),
            () => Assert.Equal("notify-selection", edgeFunctions.LastName),
            () => Assert.Equal($$"""{"matchId":"{{matchId}}"}""", edgeFunctions.LastPayloadJson));
    }

    [Fact]
    public async Task NotifyAsync_SuccesHttpSansMessage_RenvoieLeMessageParDefaut()
    {
        // Arrange
        var edgeFunctions = new InMemoryEdgeFunctions();
        edgeFunctions.Replies(true, true, new NotifySelectionResponse());
        var client = new NotifySelectionClient(edgeFunctions);

        // Act
        var result = await client.NotifyAsync(Guid.NewGuid());

        // Assert
        Assert.Equal("Impossible de notifier les joueurs. Réessaie dans un instant.", result.Error);
    }

    private static (ReferenceDataService Service, CacheProbe Probe) NewReferenceData()
    {
        var cache = new ReferenceDataCache(TimeProvider.System);
        var probe = new CacheProbe(cache);
        return (new ReferenceDataService(new Supabase.Client("http://localhost", "key"), cache), probe);
    }

    private sealed class CacheProbe
    {
        private readonly ReferenceDataCache _cache;
        private int _loads;
        private bool? _wasInvalidated;

        public CacheProbe(ReferenceDataCache cache)
        {
            _cache = cache;
            _ = _cache.GetOrAddAsync("probe", TimeSpan.FromMinutes(5), () => Task.FromResult(++_loads));
        }

        // Une clé vidée est rechargée : le compteur de chargements monte. Calculé une seule fois.
        public bool WasInvalidated() => _wasInvalidated ??=
            _cache.GetOrAddAsync("probe", TimeSpan.FromMinutes(5), () => Task.FromResult(++_loads)).Result == 2;
    }
}

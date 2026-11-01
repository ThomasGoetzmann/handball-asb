using HandballAsb.Web.Caching;

namespace HandballAsb.Web.Tests.Caching;

/// <summary>
/// Tests unitaires de <c>ReferenceDataCache</c> — pure, horloge injectée, aucun accès Supabase.
/// </summary>
public class ReferenceDataCacheTests
{
    private static readonly TimeSpan Ttl = TimeSpan.FromSeconds(60);

    private sealed class ManualTimeProvider : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 10, 2, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan delta) => _now += delta;
    }

    [Fact]
    public async Task ReutiliseLaValeurTantQueLeTtlNEstPasEcoule()
    {
        // Arrange
        var time = new ManualTimeProvider();
        var cache = new ReferenceDataCache(time);
        var calls = 0;
        Task<int> Factory() => Task.FromResult(++calls);
        await cache.GetOrAddAsync("k", Ttl, Factory);

        // Act
        time.Advance(TimeSpan.FromSeconds(59));
        var value = await cache.GetOrAddAsync("k", Ttl, Factory);

        // Assert
        Assert.Equal((1, 1), (value, calls));
    }

    [Fact]
    public async Task RechargeLaValeurUneFoisLeTtlEcoule()
    {
        // Arrange
        var time = new ManualTimeProvider();
        var cache = new ReferenceDataCache(time);
        var calls = 0;
        Task<int> Factory() => Task.FromResult(++calls);
        await cache.GetOrAddAsync("k", Ttl, Factory);

        // Act
        time.Advance(Ttl);
        var value = await cache.GetOrAddAsync("k", Ttl, Factory);

        // Assert
        Assert.Equal((2, 2), (value, calls));
    }

    [Fact]
    public async Task PartageLeChargementEnCoursEntreAppelsConcurrents()
    {
        // Arrange
        var cache = new ReferenceDataCache(new ManualTimeProvider());
        var calls = 0;
        var gate = new TaskCompletionSource<int>();
        Task<int> Factory()
        {
            calls++;
            return gate.Task;
        }

        // Act
        var first = cache.GetOrAddAsync("k", Ttl, Factory);
        var second = cache.GetOrAddAsync("k", Ttl, Factory);
        gate.SetResult(7);
        var values = await Task.WhenAll(first, second);

        // Assert
        Assert.Equal((1, "7,7"), (calls, string.Join(',', values)));
    }

    [Fact]
    public async Task NeMetPasEnCacheUnChargementEnEchec()
    {
        // Arrange
        var cache = new ReferenceDataCache(new ManualTimeProvider());
        var calls = 0;
        Task<int> Factory() => ++calls == 1 ? Task.FromException<int>(new InvalidOperationException()) : Task.FromResult(42);
        await Assert.ThrowsAsync<InvalidOperationException>(() => cache.GetOrAddAsync("k", Ttl, Factory));

        // Act
        var value = await cache.GetOrAddAsync("k", Ttl, Factory);

        // Assert
        Assert.Equal(42, value);
    }

    [Fact]
    public async Task ClearForceLeRechargementDeToutesLesCles()
    {
        // Arrange
        var cache = new ReferenceDataCache(new ManualTimeProvider());
        var calls = 0;
        Task<int> Factory() => Task.FromResult(++calls);
        await cache.GetOrAddAsync("a", Ttl, Factory);
        await cache.GetOrAddAsync("b", Ttl, Factory);

        // Act
        cache.Clear();
        await cache.GetOrAddAsync("a", Ttl, Factory);

        // Assert
        Assert.Equal(3, calls);
    }

    [Fact]
    public async Task UnChargementEnEchecNeRetireJamaisLEntreeRemplaceeParUnAutreChargement()
    {
        // Arrange : le premier chargement expire, un second le remplace, puis le premier échoue.
        var time = new ManualTimeProvider();
        var cache = new ReferenceDataCache(time);
        var premier = new TaskCompletionSource<int>();
        var second = new TaskCompletionSource<int>();
        var calls = 0;
        _ = cache.GetOrAddAsync("k", Ttl, () => premier.Task);
        time.Advance(Ttl + TimeSpan.FromSeconds(1));
        _ = cache.GetOrAddAsync("k", Ttl, () => second.Task);

        // Act
        premier.SetException(new InvalidOperationException());
        var reutilise = cache.GetOrAddAsync("k", Ttl, () =>
        {
            calls++;
            return Task.FromResult(0);
        });

        // Assert : le second chargement est toujours en cache, la fabrique n'est pas rappelée.
        Assert.Multiple(
            () => Assert.Same(second.Task, reutilise),
            () => Assert.Equal(0, calls));
    }
}

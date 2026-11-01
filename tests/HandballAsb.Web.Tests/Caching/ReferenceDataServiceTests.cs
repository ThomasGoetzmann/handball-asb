using HandballAsb.Web.Caching;

namespace HandballAsb.Web.Tests.Caching;

public class ReferenceDataServiceTests
{
    private static (ReferenceDataService Service, ReferenceDataCache Cache) Create()
    {
        var cache = new ReferenceDataCache(TimeProvider.System);
        return (new ReferenceDataService(new Supabase.Client("http://localhost", "key"), cache), cache);
    }

    [Fact]
    public async Task WriteAsync_EcritureReussie_VideLeCache()
    {
        // Arrange
        var (service, cache) = Create();
        var loads = 0;
        await cache.GetOrAddAsync("k", TimeSpan.FromMinutes(1), () => Task.FromResult(++loads));

        // Act
        await service.WriteAsync(() => Task.CompletedTask);
        await cache.GetOrAddAsync("k", TimeSpan.FromMinutes(1), () => Task.FromResult(++loads));

        // Assert
        Assert.Equal(2, loads);
    }

    [Fact]
    public async Task WriteAsync_EcritureEnEchec_GardeLeCacheEtRelaieLErreur()
    {
        // Arrange
        var (service, cache) = Create();
        var loads = 0;
        await cache.GetOrAddAsync("k", TimeSpan.FromMinutes(1), () => Task.FromResult(++loads));

        // Act
        var act = () => service.WriteAsync(() => throw new InvalidOperationException("refusé"));
        await Assert.ThrowsAsync<InvalidOperationException>(act);
        await cache.GetOrAddAsync("k", TimeSpan.FromMinutes(1), () => Task.FromResult(++loads));

        // Assert
        Assert.Equal(1, loads);
    }
}

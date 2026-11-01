using HandballAsb.Web.Caching;
using HandballAsb.Web.Models;
using HandballAsb.Web.Profile;

namespace HandballAsb.Web.Tests.Profile;

/// <summary>
/// Tests de <c>ProfileService.UpdateDisplayNameAsync</c> (spec #56), via l'adapter en mémoire de
/// <see cref="IProfileStore"/> — aucun accès Supabase.
/// </summary>
public class ProfileServiceUpdateDisplayNameTests
{
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(5);

    private readonly InMemoryProfileStore _store = new();
    private readonly ReferenceDataCache _cache = new(TimeProvider.System);
    private readonly Guid _userId = Guid.NewGuid();

    private ProfileService Sut()
    {
        var client = new Supabase.Client("http://localhost:1", "anon-key");
        return new ProfileService(_store, new ReferenceDataService(client, _cache));
    }

    [Fact]
    public async Task EnregistreLeNomNormalise()
    {
        // Arrange
        _store.Users.Add(new UserRow { Id = _userId, DisplayName = "Ancien" });

        // Act
        await Sut().UpdateDisplayNameAsync(_userId, "  Nouveau  ");

        // Assert
        Assert.Equal("Nouveau", Assert.Single(_store.UpdatedUsers).DisplayName);
    }

    [Fact]
    public async Task InvalideLesDonneesDeReferenceEnCache()
    {
        // Arrange
        _store.Users.Add(new UserRow { Id = _userId, DisplayName = "Ancien" });
        await _cache.GetOrAddAsync("users", Ttl, () => Task.FromResult(1));
        var calls = 0;

        // Act
        await Sut().UpdateDisplayNameAsync(_userId, "Nouveau");

        // Assert : le chargement est refait, la valeur en cache a été effacée.
        var value = await _cache.GetOrAddAsync("users", Ttl, () => Task.FromResult(++calls + 1));
        Assert.Equal(2, value);
    }
}

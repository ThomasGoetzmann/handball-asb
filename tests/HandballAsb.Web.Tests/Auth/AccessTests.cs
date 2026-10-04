using HandballAsb.Web.Auth;
using HandballAsb.Web.Caching;

namespace HandballAsb.Web.Tests.Auth;

public class AccessTests
{
    private static readonly Guid UserId = Guid.NewGuid();

    private static (Access Access, InMemoryAccessStore Store) Create()
    {
        var store = new InMemoryAccessStore();
        return (new Access(store, new ReferenceDataCache(TimeProvider.System)), store);
    }

    [Fact]
    public async Task HasAnyTeamAsync_AvecVoirStatistiquesSansAdhesion_RetourneVrai()
    {
        // Arrange
        var (access, store) = Create();
        store.GrantedPermissions.Add(Permissions.VoirStatistiques);

        // Act
        var result = await access.HasAnyTeamAsync(UserId);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public async Task HasAnyTeamAsync_AvecAdhesionActiveSansPermission_RetourneVrai()
    {
        // Arrange
        var (access, store) = Create();
        store.HasMembership = true;

        // Act
        var result = await access.HasAnyTeamAsync(UserId);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public async Task HasAnyTeamAsync_SansAdhesionNiPermission_RetourneFaux()
    {
        // Arrange
        var (access, _) = Create();

        // Act
        var result = await access.HasAnyTeamAsync(UserId);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task LoadTeamOptionsAsync_DeuxAppelsRapproches_InterrogeLeStoreUneSeuleFois()
    {
        // Arrange
        var (access, store) = Create();
        store.TeamOptions.Add(new TeamOption(Guid.NewGuid(), "SM", IsPlayer: true, IsCoachOrAdmin: false));

        // Act
        await access.LoadTeamOptionsAsync(UserId);
        var options = await access.LoadTeamOptionsAsync(UserId);

        // Assert
        Assert.Multiple(
            () => Assert.Single(options),
            () => Assert.Equal(1, store.LoadTeamOptionsCalls));
    }

    [Fact]
    public async Task CanManageUsersAsync_AvecUneAutrePermissionSeulement_RetourneFaux()
    {
        // Arrange
        var (access, store) = Create();
        store.GrantedPermissions.Add(Permissions.DeclencherScraper);

        // Act
        var result = await access.CanManageUsersAsync(UserId);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task CanTriggerScraperAsync_AvecLaPermission_RetourneVrai()
    {
        // Arrange
        var (access, store) = Create();
        store.GrantedPermissions.Add(Permissions.DeclencherScraper);

        // Act
        var result = await access.CanTriggerScraperAsync(UserId);

        // Assert
        Assert.True(result);
    }
}

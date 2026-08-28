using HandballAsb.Web.Matches;

namespace HandballAsb.Web.Tests.Matches;

/// <summary>
/// Tests unitaires de <c>MatchService.IsCacheHit</c> — cache de <c>LoadUpcomingAsync</c> (30s,
/// pour ne pas tout recharger à chaque navigation Match/Entraînement). Pure, aucun accès Supabase,
/// donc testable directement.
/// </summary>
public class MatchServiceIsCacheHitTests
{
    private static readonly Guid TeamId = Guid.NewGuid();
    private static readonly Guid UserId = Guid.NewGuid();
    private const MatchDisplayHorizon Horizon = MatchDisplayHorizon.OneMonth;
    private static readonly DateTime CachedAt = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void MemeEquipeMemeUtilisateurMemeHorizonDansLaFenetre_EstUnHit()
    {
        // Arrange
        var now = CachedAt.AddSeconds(29);

        // Act
        var isHit = MatchService.IsCacheHit(TeamId, UserId, Horizon, CachedAt, TeamId, UserId, Horizon, now);

        // Assert
        Assert.True(isHit);
    }

    [Fact]
    public void ExactementTrenteSecondes_NEstPlusUnHit()
    {
        // Arrange
        var now = CachedAt.AddSeconds(30);

        // Act
        var isHit = MatchService.IsCacheHit(TeamId, UserId, Horizon, CachedAt, TeamId, UserId, Horizon, now);

        // Assert
        Assert.False(isHit);
    }

    [Fact]
    public void EquipeDifferente_NEstJamaisUnHit()
    {
        // Arrange
        var now = CachedAt.AddSeconds(1);
        var autreEquipe = Guid.NewGuid();

        // Act
        var isHit = MatchService.IsCacheHit(TeamId, UserId, Horizon, CachedAt, autreEquipe, UserId, Horizon, now);

        // Assert
        Assert.False(isHit);
    }

    [Fact]
    public void UtilisateurDifferent_NEstJamaisUnHit()
    {
        // Arrange
        var now = CachedAt.AddSeconds(1);
        var autreUtilisateur = Guid.NewGuid();

        // Act
        var isHit = MatchService.IsCacheHit(TeamId, UserId, Horizon, CachedAt, TeamId, autreUtilisateur, Horizon, now);

        // Assert
        Assert.False(isHit);
    }

    [Fact]
    public void HorizonDifferent_NEstJamaisUnHit()
    {
        // Arrange
        var now = CachedAt.AddSeconds(1);

        // Act
        var isHit = MatchService.IsCacheHit(
            TeamId, UserId, Horizon, CachedAt, TeamId, UserId, MatchDisplayHorizon.ThreeMonths, now);

        // Assert
        Assert.False(isHit);
    }
}

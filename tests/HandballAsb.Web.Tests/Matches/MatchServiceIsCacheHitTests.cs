using HandballAsb.Web.Matches;
using HandballAsb.Web.Models;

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
    private const PastRdvVisibilityPreference PastVisibility = PastRdvVisibilityPreference.NextDay;
    private static readonly DateTime CachedAt = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void MemeEquipeMemeUtilisateurMemeHorizonMemePastVisibilityDansLaFenetre_EstUnHit()
    {
        // Arrange
        var now = CachedAt.AddSeconds(29);

        // Act
        var isHit = MatchService.IsCacheHit(
            TeamId, UserId, Horizon, PastVisibility, CachedAt, TeamId, UserId, Horizon, PastVisibility, now);

        // Assert
        Assert.True(isHit);
    }

    [Fact]
    public void ExactementTrenteSecondes_NEstPlusUnHit()
    {
        // Arrange
        var now = CachedAt.AddSeconds(30);

        // Act
        var isHit = MatchService.IsCacheHit(
            TeamId, UserId, Horizon, PastVisibility, CachedAt, TeamId, UserId, Horizon, PastVisibility, now);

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
        var isHit = MatchService.IsCacheHit(
            TeamId, UserId, Horizon, PastVisibility, CachedAt, autreEquipe, UserId, Horizon, PastVisibility, now);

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
        var isHit = MatchService.IsCacheHit(
            TeamId, UserId, Horizon, PastVisibility, CachedAt, TeamId, autreUtilisateur, Horizon, PastVisibility, now);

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
            TeamId, UserId, Horizon, PastVisibility, CachedAt, TeamId, UserId, MatchDisplayHorizon.ThreeMonths, PastVisibility, now);

        // Assert
        Assert.False(isHit);
    }

    [Fact]
    public void PastVisibilityDifferente_NEstJamaisUnHit()
    {
        // Arrange
        var now = CachedAt.AddSeconds(1);

        // Act
        var isHit = MatchService.IsCacheHit(
            TeamId, UserId, Horizon, PastVisibility, CachedAt, TeamId, UserId, Horizon, PastRdvVisibilityPreference.Never, now);

        // Assert
        Assert.False(isHit);
    }
}

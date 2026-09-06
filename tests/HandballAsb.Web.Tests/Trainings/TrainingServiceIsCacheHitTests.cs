using HandballAsb.Web.Models;
using HandballAsb.Web.Trainings;

namespace HandballAsb.Web.Tests.Trainings;

/// <summary>
/// Tests unitaires de <c>TrainingService.IsCacheHit</c> — cache de <c>LoadUpcomingAsync</c> (30s,
/// pour ne pas tout recharger à chaque navigation Entraînement/Match). Pure, aucun accès Supabase,
/// donc testable directement.
/// </summary>
public class TrainingServiceIsCacheHitTests
{
    private static readonly Guid TeamId = Guid.NewGuid();
    private static readonly Guid UserId = Guid.NewGuid();
    private const PastRdvVisibilityPreference PastVisibility = PastRdvVisibilityPreference.NextDay;
    private static readonly DateTime CachedAt = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void MemeEquipeMemeUtilisateurMemePastVisibilityDansLaFenetre_EstUnHit()
    {
        // Arrange
        var now = CachedAt.AddSeconds(29);

        // Act
        var isHit = TrainingService.IsCacheHit(TeamId, UserId, PastVisibility, CachedAt, TeamId, UserId, PastVisibility, now);

        // Assert
        Assert.True(isHit);
    }

    [Fact]
    public void ExactementTrenteSecondes_NEstPlusUnHit()
    {
        // Arrange
        var now = CachedAt.AddSeconds(30);

        // Act
        var isHit = TrainingService.IsCacheHit(TeamId, UserId, PastVisibility, CachedAt, TeamId, UserId, PastVisibility, now);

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
        var isHit = TrainingService.IsCacheHit(TeamId, UserId, PastVisibility, CachedAt, autreEquipe, UserId, PastVisibility, now);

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
        var isHit = TrainingService.IsCacheHit(TeamId, UserId, PastVisibility, CachedAt, TeamId, autreUtilisateur, PastVisibility, now);

        // Assert
        Assert.False(isHit);
    }

    [Fact]
    public void PastVisibilityDifferente_NEstJamaisUnHit()
    {
        // Arrange
        var now = CachedAt.AddSeconds(1);

        // Act
        var isHit = TrainingService.IsCacheHit(
            TeamId, UserId, PastVisibility, CachedAt, TeamId, UserId, PastRdvVisibilityPreference.Never, now);

        // Assert
        Assert.False(isHit);
    }
}

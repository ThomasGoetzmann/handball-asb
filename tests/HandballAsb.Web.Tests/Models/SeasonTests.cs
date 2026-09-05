using HandballAsb.Web.Models;

namespace HandballAsb.Web.Tests.Models;

/// <summary>
/// Tests unitaires de <c>Season</c> — pivot au 1er juillet (CONTEXT.md § Saison).
/// </summary>
public class SeasonTests
{
    [Fact]
    public void StartDateFor_DateEnAout_RetourneLe1erJuilletDeLaMemeAnnee()
    {
        // Arrange
        var at = new DateTime(2026, 8, 15, 0, 0, 0, DateTimeKind.Utc);

        // Act
        var seasonStart = Season.StartDateFor(at);

        // Assert
        Assert.Equal(new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Utc), seasonStart);
    }

    [Fact]
    public void StartDateFor_DateEnMai_RetourneLe1erJuilletDeLAnneePrecedente()
    {
        // Arrange
        var at = new DateTime(2026, 5, 10, 0, 0, 0, DateTimeKind.Utc);

        // Act
        var seasonStart = Season.StartDateFor(at);

        // Assert
        Assert.Equal(new DateTime(2025, 7, 1, 0, 0, 0, DateTimeKind.Utc), seasonStart);
    }

    [Fact]
    public void IsFullyElapsed_SaisonEnCours_RetourneFaux()
    {
        // Arrange
        var currentSeasonStart = new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Utc);
        var now = new DateTime(2026, 9, 5, 0, 0, 0, DateTimeKind.Utc);

        // Act
        var isFullyElapsed = Season.IsFullyElapsed(currentSeasonStart, now);

        // Assert
        Assert.False(isFullyElapsed);
    }

    [Fact]
    public void IsFullyElapsed_SaisonPasseeDontLe1erJuilletSuivantEstFranchi_RetourneVrai()
    {
        // Arrange
        var pastSeasonStart = new DateTime(2025, 7, 1, 0, 0, 0, DateTimeKind.Utc);
        var now = new DateTime(2026, 9, 5, 0, 0, 0, DateTimeKind.Utc);

        // Act
        var isFullyElapsed = Season.IsFullyElapsed(pastSeasonStart, now);

        // Assert
        Assert.True(isFullyElapsed);
    }
}

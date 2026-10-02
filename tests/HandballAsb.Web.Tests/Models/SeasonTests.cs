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

    [Fact]
    public void AvailableStatsStartMonths_DebutOctobre_RetourneSeptembreEtOctobre()
    {
        // Arrange
        var now = new DateTime(2026, 10, 2, 18, 0, 0, DateTimeKind.Utc);

        // Act
        var months = Season.AvailableStatsStartMonths(now);

        // Assert
        Assert.Equal(
            [
                new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc),
            ],
            months);
    }

    [Fact]
    public void AvailableStatsStartMonths_MilieuFevrier_RetourneDeSeptembreAFevrierDeLaSaisonEnCours()
    {
        // Arrange
        var now = new DateTime(2027, 2, 15, 18, 0, 0, DateTimeKind.Utc);

        // Act
        var months = Season.AvailableStatsStartMonths(now);

        // Assert
        Assert.Equal(
            [
                new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(2027, 2, 1, 0, 0, 0, DateTimeKind.Utc),
            ],
            months);
    }

    [Theory]
    [InlineData(2026, 7, 1, 0)]
    [InlineData(2026, 8, 31, 0)]
    [InlineData(2026, 9, 1, 1)]
    [InlineData(2027, 6, 30, 10)]
    [InlineData(2027, 7, 1, 0)]
    public void AvailableStatsStartMonths_AuxFrontieres_RetourneLeNombreDeMoisAttendu(int year, int month, int day, int expectedCount)
    {
        // Arrange
        var now = new DateTime(year, month, day, 12, 0, 0, DateTimeKind.Utc);

        // Act
        var months = Season.AvailableStatsStartMonths(now);

        // Assert
        Assert.Equal(expectedCount, months.Count);
    }

    [Fact]
    public void ResolveStatsStartMonth_RienDeMemorise_RetourneSeptembre()
    {
        // Arrange
        var now = new DateTime(2026, 10, 2, 18, 0, 0, DateTimeKind.Utc);

        // Act
        var startMonth = Season.ResolveStatsStartMonth(null, now);

        // Assert
        Assert.Equal(new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc), startMonth);
    }

    [Fact]
    public void ResolveStatsStartMonth_DebutDeSaisonChoisiExplicitement_RetourneNull()
    {
        // Arrange
        var now = new DateTime(2026, 10, 2, 18, 0, 0, DateTimeKind.Utc);

        // Act
        var startMonth = Season.ResolveStatsStartMonth(string.Empty, now);

        // Assert
        Assert.Null(startMonth);
    }

    [Fact]
    public void ResolveStatsStartMonth_MoisMemorisePropose_RetourneCeMois()
    {
        // Arrange
        var now = new DateTime(2026, 11, 20, 18, 0, 0, DateTimeKind.Utc);

        // Act
        var startMonth = Season.ResolveStatsStartMonth("2026-10", now);

        // Assert
        Assert.Equal(new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc), startMonth);
    }

    [Fact]
    public void ResolveStatsStartMonth_MoisMemoriseDUneSaisonPrecedente_RetourneSeptembre()
    {
        // Arrange
        var now = new DateTime(2026, 10, 2, 18, 0, 0, DateTimeKind.Utc);

        // Act
        var startMonth = Season.ResolveStatsStartMonth("2026-03", now);

        // Assert
        Assert.Equal(new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc), startMonth);
    }

    [Fact]
    public void ResolveStatsStartMonth_RienDeMemoriseEnJuillet_RetourneNull()
    {
        // Arrange
        var now = new DateTime(2026, 7, 10, 12, 0, 0, DateTimeKind.Utc);

        // Act
        var startMonth = Season.ResolveStatsStartMonth(null, now);

        // Assert
        Assert.Null(startMonth);
    }
}

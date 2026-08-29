using HandballAsb.Web.Matches;
using HandballAsb.Web.Models;

namespace HandballAsb.Web.Tests.Matches;

/// <summary>
/// Tests unitaires de <c>MatchService.ApplyManualUpdate</c> (modification d'un Rdv manuel,
/// issue #27) — pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class MatchServiceApplyManualUpdateTests
{
    private static MatchRow Manual() => new()
    {
        Id = Guid.NewGuid(),
        TeamId = Guid.NewGuid(),
        CompetitionId = Guid.NewGuid(),
        Opponent = "HBC Rhenan",
        IsHome = true,
        StartsAt = new DateTime(2026, 11, 8, 19, 0, 0, DateTimeKind.Utc),
        Location = "Gymnase de Betschdorf",
        Source = "manual",
    };

    [Fact]
    public void ModifieLesInformationsDUnMatchManuel()
    {
        // Arrange
        var match = Manual();
        var newStartsAt = new DateTime(2026, 11, 15, 15, 0, 0, DateTimeKind.Utc);

        // Act
        var updated = MatchService.ApplyManualUpdate(match, "ASL Schweighouse", false, newStartsAt, "Salle des sports");

        // Assert
        Assert.Multiple(
            () => Assert.Equal("ASL Schweighouse", updated.Opponent),
            () => Assert.False(updated.IsHome),
            () => Assert.Equal(newStartsAt, updated.StartsAt),
            () => Assert.Equal("Salle des sports", updated.Location));
    }

    [Fact]
    public void MatchScrapeLeveInvalidOperationException()
    {
        // Arrange
        var match = Manual();
        match.Source = "ffhb_scraping";

        // Act / Assert
        Assert.Throws<InvalidOperationException>(
            () => MatchService.ApplyManualUpdate(match, match.Opponent!, match.IsHome, match.StartsAt, match.Location));
    }

    [Fact]
    public void AdversaireVideApresTrimLeveArgumentException()
    {
        // Arrange
        var match = Manual();

        // Act / Assert
        Assert.Throws<ArgumentException>(() => MatchService.ApplyManualUpdate(match, "   ", match.IsHome, match.StartsAt, match.Location));
    }
}

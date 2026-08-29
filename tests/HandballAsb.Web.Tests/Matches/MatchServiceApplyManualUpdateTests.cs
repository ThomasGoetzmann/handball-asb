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
        var newCompetitionId = Guid.NewGuid();
        var newStartsAt = new DateTime(2026, 11, 15, 15, 0, 0, DateTimeKind.Utc);

        // Act
        var updated = MatchService.ApplyManualUpdate(match, newCompetitionId, "ASL Schweighouse", false, newStartsAt, "Salle des sports");

        // Assert
        Assert.Multiple(
            () => Assert.Equal(newCompetitionId, updated.CompetitionId),
            () => Assert.Equal("ASL Schweighouse", updated.Opponent),
            () => Assert.False(updated.IsHome),
            () => Assert.Equal(newStartsAt, updated.StartsAt),
            () => Assert.Equal("Salle des sports", updated.Location));
    }

    [Fact]
    public void MatchScrapeBasculeEnSourceManuelleApresModification()
    {
        // Arrange : "Modifier" est désormais disponible pour tout Match, pas seulement les manuels
        // (issue #85) — la correction protège la ligne d'un futur re-scrape en la faisant basculer
        // en source=manual.
        var match = Manual();
        match.Source = "ffhb_scraping";

        // Act
        var updated = MatchService.ApplyManualUpdate(
            match, match.CompetitionId, match.Opponent!, match.IsHome, match.StartsAt, match.Location);

        // Assert
        Assert.Equal("manual", updated.Source);
    }

    [Fact]
    public void AdversaireVideApresTrimLeveArgumentException()
    {
        // Arrange
        var match = Manual();

        // Act / Assert
        Assert.Throws<ArgumentException>(
            () => MatchService.ApplyManualUpdate(match, match.CompetitionId, "   ", match.IsHome, match.StartsAt, match.Location));
    }

    [Fact]
    public void LieuVideApresTrimRetombeSurLaSalleDeBetschdorf()
    {
        // Arrange : lieu laissé vide (issue #85) — même règle qu'à la création, voir
        // MatchServiceBuildManualMatchTests.
        var match = Manual();

        // Act
        var updated = MatchService.ApplyManualUpdate(match, match.CompetitionId, match.Opponent!, match.IsHome, match.StartsAt, "   ");

        // Assert
        Assert.Equal("Complexe sportif, Rue des Sports, 67660 Betschdorf", updated.Location);
    }
}

using HandballAsb.Web.Matches;
using HandballAsb.Web.Models;

namespace HandballAsb.Web.Tests.Matches;

/// <summary>
/// Tests unitaires de <c>MatchService.BuildManualMatch</c> (Rdv manuel, issue #27) —
/// pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class MatchServiceBuildManualMatchTests
{
    [Fact]
    public void ConstruitUnMatchSourceManuelle()
    {
        // Arrange
        var teamId = Guid.NewGuid();
        var competitionId = Guid.NewGuid();
        var startsAt = new DateTime(2026, 11, 8, 19, 0, 0, DateTimeKind.Utc);

        // Act
        var match = MatchService.BuildManualMatch(teamId, competitionId, "HBC Rhenan", true, startsAt, "Gymnase de Betschdorf");

        // Assert
        Assert.Multiple(
            () => Assert.Equal(teamId, match.TeamId),
            () => Assert.Equal(competitionId, match.CompetitionId),
            () => Assert.Equal("HBC Rhenan", match.Opponent),
            () => Assert.True(match.IsHome),
            () => Assert.Equal(startsAt, match.StartsAt),
            () => Assert.Equal("Gymnase de Betschdorf", match.Location),
            () => Assert.Equal(MatchSource.Manual, match.Source));
    }

    [Fact]
    public void AdversaireVideApresTrimLeveArgumentException()
    {
        // Arrange
        var teamId = Guid.NewGuid();
        var competitionId = Guid.NewGuid();

        // Act / Assert
        Assert.Throws<ArgumentException>(() => MatchService.BuildManualMatch(teamId, competitionId, "   ", true, null, null));
    }

    [Fact]
    public void LieuVideApresTrimRetombeSurLaSalleDeBetschdorf()
    {
        // Arrange : lieu laissé vide (issue #85) — "Optionnel. Par défaut : à Betschdorf" dans le
        // formulaire, même adresse que les Matchs à domicile seedés.
        var teamId = Guid.NewGuid();
        var competitionId = Guid.NewGuid();

        // Act
        var match = MatchService.BuildManualMatch(teamId, competitionId, "HBC Rhenan", true, null, "   ");

        // Assert
        Assert.Equal("Complexe sportif, Rue des Sports, 67660 Betschdorf", match.Location);
    }

    [Fact]
    public void DateNonEncoreFixeeEstAcceptee()
    {
        // Arrange
        var teamId = Guid.NewGuid();
        var competitionId = Guid.NewGuid();

        // Act
        var match = MatchService.BuildManualMatch(teamId, competitionId, "AS Soufflenheim", null, null, null);

        // Assert
        Assert.Null(match.StartsAt);
    }
}

using HandballAsb.Web.Matches;

namespace HandballAsb.Web.Tests.Matches;

/// <summary>
/// Tests unitaires de <c>MatchService.IsSelectionReadOnly</c> (Sélection figée une fois le Match
/// passé, #89) — pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class MatchServiceIsSelectionReadOnlyTests
{
    private static readonly DateTime StartsAt = new(2026, 9, 13, 15, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void EstModifiableAvantLeMatch()
    {
        // Arrange
        var now = StartsAt.AddHours(-1);

        // Act
        var readOnly = MatchService.IsSelectionReadOnly(StartsAt, now);

        // Assert
        Assert.False(readOnly);
    }

    [Fact]
    public void EstFigeeUneFoisLeMatchPasse()
    {
        // Arrange
        var now = StartsAt.AddHours(1);

        // Act
        var readOnly = MatchService.IsSelectionReadOnly(StartsAt, now);

        // Assert
        Assert.True(readOnly);
    }
}

using HandballAsb.Web.Selection;

namespace HandballAsb.Web.Tests.Selection;

/// <summary>
/// Tests unitaires de <c>SelectionService.IsSelectionReadOnly</c> (Sélection figée une fois le Match
/// passé, #89) — pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class SelectionServiceIsSelectionReadOnlyTests
{
    private static readonly DateTime StartsAt = new(2026, 9, 13, 15, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void EstModifiableAvantLeMatch()
    {
        // Arrange
        var now = StartsAt.AddHours(-1);

        // Act
        var readOnly = SelectionService.IsSelectionReadOnly(StartsAt, now);

        // Assert
        Assert.False(readOnly);
    }

    [Fact]
    public void EstFigeeUneFoisLeMatchPasse()
    {
        // Arrange
        var now = StartsAt.AddHours(1);

        // Act
        var readOnly = SelectionService.IsSelectionReadOnly(StartsAt, now);

        // Assert
        Assert.True(readOnly);
    }

    [Fact]
    public void EstFigeeExactementAuCoupDEnvoi()
    {
        // Act
        var readOnly = SelectionService.IsSelectionReadOnly(StartsAt, StartsAt);

        // Assert
        Assert.True(readOnly);
    }
}

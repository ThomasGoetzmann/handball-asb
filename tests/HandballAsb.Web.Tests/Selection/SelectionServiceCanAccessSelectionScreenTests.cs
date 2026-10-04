using HandballAsb.Web.Matches;
using HandballAsb.Web.Selection;

namespace HandballAsb.Web.Tests.Selection;

/// <summary>
/// Tests unitaires de <c>SelectionService.CanAccessSelectionScreen</c> (garde-fous #118 : redirection
/// si le Match est annulé ou pas encore daté) — pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class SelectionServiceCanAccessSelectionScreenTests
{
    [Fact]
    public void AutoriseUnMatchDateEtNonAnnule()
    {
        // Arrange

        // Act
        var canAccess = SelectionService.CanAccessSelectionScreen(cancelled: false, startsAt: new DateTime(2026, 9, 13));

        // Assert
        Assert.True(canAccess);
    }

    [Fact]
    public void RefuseUnMatchAnnule()
    {
        // Arrange

        // Act
        var canAccess = SelectionService.CanAccessSelectionScreen(cancelled: true, startsAt: new DateTime(2026, 9, 13));

        // Assert
        Assert.False(canAccess);
    }

    [Fact]
    public void RefuseUnMatchPasEncoreDate()
    {
        // Arrange

        // Act
        var canAccess = SelectionService.CanAccessSelectionScreen(cancelled: false, startsAt: null);

        // Assert
        Assert.False(canAccess);
    }
}

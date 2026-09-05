using HandballAsb.Web.Matches;

namespace HandballAsb.Web.Tests.Matches;

/// <summary>
/// Tests unitaires de <c>MatchService.CanAccessSelectionScreen</c> (garde-fous #118 : redirection
/// si le Match est annulé ou pas encore daté) — pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class MatchServiceCanAccessSelectionScreenTests
{
    [Fact]
    public void AutoriseUnMatchDateEtNonAnnule()
    {
        // Arrange

        // Act
        var canAccess = MatchService.CanAccessSelectionScreen(cancelled: false, startsAt: new DateTime(2026, 9, 13));

        // Assert
        Assert.True(canAccess);
    }

    [Fact]
    public void RefuseUnMatchAnnule()
    {
        // Arrange

        // Act
        var canAccess = MatchService.CanAccessSelectionScreen(cancelled: true, startsAt: new DateTime(2026, 9, 13));

        // Assert
        Assert.False(canAccess);
    }

    [Fact]
    public void RefuseUnMatchPasEncoreDate()
    {
        // Arrange

        // Act
        var canAccess = MatchService.CanAccessSelectionScreen(cancelled: false, startsAt: null);

        // Assert
        Assert.False(canAccess);
    }
}

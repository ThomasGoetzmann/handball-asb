using HandballAsb.Web.Models;

namespace HandballAsb.Web.Tests.Models;

/// <summary>
/// Tests unitaires de <c>RdvVisibility.IsPast</c> (CONTEXT.md § Rdv, issue #136) — pure,
/// aucun accès Supabase, donc testable directement.
/// </summary>
public class RdvVisibilityTests
{
    private static readonly DateTime Now = new(2026, 1, 1);

    [Fact]
    public void RdvDansLeFutur_NEstPasPasse()
    {
        // Arrange
        var startsAt = Now.AddMinutes(1);

        // Act
        var isPast = RdvVisibility.IsPast(startsAt, Now);

        // Assert
        Assert.False(isPast);
    }

    [Fact]
    public void RdvDansLePasse_EstPasse()
    {
        // Arrange
        var startsAt = Now.AddMinutes(-1);

        // Act
        var isPast = RdvVisibility.IsPast(startsAt, Now);

        // Assert
        Assert.True(isPast);
    }

    [Fact]
    public void RdvExactementSurMaintenant_EstPasse()
    {
        // Act
        var isPast = RdvVisibility.IsPast(Now, Now);

        // Assert
        Assert.True(isPast);
    }
}

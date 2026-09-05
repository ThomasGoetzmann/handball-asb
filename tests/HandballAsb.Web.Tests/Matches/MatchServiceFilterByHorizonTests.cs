using HandballAsb.Web.Matches;
using HandballAsb.Web.Models;

namespace HandballAsb.Web.Tests.Matches;

/// <summary>
/// Tests unitaires de <c>MatchService.FilterByHorizon</c> (Préférences ⚙, spec §7.1) — pure,
/// aucun accès Supabase, donc testable directement.
/// </summary>
public class MatchServiceFilterByHorizonTests
{
    private static readonly DateTime Now = new(2026, 1, 1);

    private static MatchRow Match(DateTime? startsAt, string opponent) => new()
    {
        Id = Guid.NewGuid(),
        TeamId = Guid.NewGuid(),
        CompetitionId = Guid.NewGuid(),
        StartsAt = startsAt,
        Opponent = opponent,
        Source = "manual",
    };

    [Fact]
    public void UnMoisExcluLesMatchsAuDelaDUnMois()
    {
        // Arrange
        var dansUnMois = Match(Now.AddDays(20), "DansUnMois");
        var dansDeuxMois = Match(Now.AddMonths(2), "DansDeuxMois");

        // Act
        var filtered = MatchService.FilterByHorizon([dansUnMois, dansDeuxMois], MatchDisplayHorizon.OneMonth, Now);

        // Assert
        Assert.Equal(["DansUnMois"], filtered.Select(m => m.Opponent));
    }

    [Fact]
    public void TroisMoisExcluLesMatchsAuDelaDeTroisMois()
    {
        // Arrange
        var dansDeuxMois = Match(Now.AddMonths(2), "DansDeuxMois");
        var dansQuatreMois = Match(Now.AddMonths(4), "DansQuatreMois");

        // Act
        var filtered = MatchService.FilterByHorizon([dansDeuxMois, dansQuatreMois], MatchDisplayHorizon.ThreeMonths, Now);

        // Assert
        Assert.Equal(["DansDeuxMois"], filtered.Select(m => m.Opponent));
    }

    [Fact]
    public void TouteLaSaisonNExcluAucunMatchDate()
    {
        // Arrange
        var dansUnAn = Match(Now.AddYears(1), "DansUnAn");

        // Act
        var filtered = MatchService.FilterByHorizon([dansUnAn], MatchDisplayHorizon.WholeSeason, Now);

        // Assert
        Assert.Equal(["DansUnAn"], filtered.Select(m => m.Opponent));
    }

    [Fact]
    public void GardeToujoursLesMatchsSansDateQuelQueSoitLHorizon()
    {
        // Arrange
        var sansDate = Match(null, "SansDate");

        // Act
        var filtered = MatchService.FilterByHorizon([sansDate], MatchDisplayHorizon.OneMonth, Now);

        // Assert
        Assert.Equal(["SansDate"], filtered.Select(m => m.Opponent));
    }

    [Fact]
    public void GardeLeMatchExactementSurLeCutoff()
    {
        // Arrange
        var surLeCutoff = Match(Now.AddMonths(1), "SurLeCutoff");

        // Act
        var filtered = MatchService.FilterByHorizon([surLeCutoff], MatchDisplayHorizon.OneMonth, Now);

        // Assert
        Assert.Equal(["SurLeCutoff"], filtered.Select(m => m.Opponent));
    }

    [Fact]
    public void ExcluLeMatchPasseQuelQueSoitLHorizon()
    {
        // Arrange
        var passe = Match(Now.AddDays(-1), "Passe");

        // Act
        var filtered = MatchService.FilterByHorizon([passe], MatchDisplayHorizon.WholeSeason, Now);

        // Assert
        Assert.Empty(filtered);
    }

    [Fact]
    public void ExcluLeMatchExactementSurMaintenant()
    {
        // Arrange
        var surMaintenant = Match(Now, "SurMaintenant");

        // Act
        var filtered = MatchService.FilterByHorizon([surMaintenant], MatchDisplayHorizon.WholeSeason, Now);

        // Assert
        Assert.Empty(filtered);
    }
}

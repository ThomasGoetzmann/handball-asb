using HandballAsb.Web.Matches;
using HandballAsb.Web.Models;

namespace HandballAsb.Web.Tests.Matches;

/// <summary>
/// Tests unitaires de <c>MatchService.OrderForDisplay</c> (spec §7.1) — pure, aucun accès Supabase,
/// donc testable directement.
/// </summary>
public class MatchServiceOrderForDisplayTests
{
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
    public void TrieLesMatchsDatesDuPlusProcheAuPlusLointain()
    {
        // Arrange
        var lointain = Match(new DateTime(2026, 12, 1), "Lointain");
        var proche = Match(new DateTime(2026, 11, 1), "Proche");

        // Act
        var ordered = MatchService.OrderForDisplay([lointain, proche]);

        // Assert
        Assert.Equal(["Proche", "Lointain"], ordered.Select(m => m.Opponent));
    }

    [Fact]
    public void PlaceLesMatchsSansDateApresLesMatchsDates()
    {
        // Arrange
        var sansDate = Match(null, "SansDate");
        var date = Match(new DateTime(2026, 11, 1), "Date");

        // Act
        var ordered = MatchService.OrderForDisplay([sansDate, date]);

        // Assert
        Assert.Equal(["Date", "SansDate"], ordered.Select(m => m.Opponent));
    }
}

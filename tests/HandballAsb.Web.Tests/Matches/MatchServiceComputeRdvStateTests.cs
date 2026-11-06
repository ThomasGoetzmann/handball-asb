using HandballAsb.Web.Matches;

namespace HandballAsb.Web.Tests.Matches;

/// <summary>États « Terminé » / « En cours » d'une carte Match : pure, testée directement en unitaire.</summary>
public class MatchServiceComputeRdvStateTests
{
    private static readonly DateTime Now = new(2026, 11, 6, 15, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(-30, false, false)]
    [InlineData(60, true, true)]
    [InlineData(119, true, true)]
    [InlineData(120, true, false)]
    [InlineData(180, true, false)]
    public void Match_EstTermineDesLeDebutEtEnCoursPendantDeuxHeures(int minutesSinceStart, bool finished, bool inProgress)
    {
        // Arrange
        var startsAt = Now.AddMinutes(-minutesSinceStart);

        // Act
        var state = MatchService.ComputeRdvState(startsAt, Now);

        // Assert
        Assert.Equal((finished, inProgress), state);
    }

    [Fact]
    public void MatchSansDate_NEstNiTermineNiEnCours()
    {
        // Act
        var state = MatchService.ComputeRdvState(null, Now);

        // Assert
        Assert.Equal((false, false), state);
    }
}

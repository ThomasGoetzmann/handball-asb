using HandballAsb.Web.Matches;
using HandballAsb.Web.Models;
using HandballAsb.Web.Rdv;

namespace HandballAsb.Web.Tests.Matches;

/// <summary>Construction d'une carte Match à partir de sa ligne : pure, testée directement en unitaire.</summary>
public class MatchServiceToCardTests
{
    private static readonly DateTime Now = new(2026, 11, 6, 15, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void MatchCommenceDepuisUneHeure_EstTermineEtEnCours()
    {
        // Arrange
        var row = new MatchRow { Id = Guid.NewGuid(), StartsAt = Now.AddHours(-1), Opponent = "Haguenau" };
        var teamId = Guid.NewGuid();
        var roster = new Roster([], ["Alice"], []);

        // Act
        var card = MatchService.ToCard(row, "SM1", teamId, roster, "absent", Now);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(row.Id, card.MatchId),
            () => Assert.Equal("SM1", card.CompetitionLabel),
            () => Assert.Equal("Haguenau", card.Opponent),
            () => Assert.Equal(teamId, card.TeamId),
            () => Assert.Equal(["Alice"], card.AbsentNames),
            () => Assert.Equal("absent", card.MyResponse),
            () => Assert.True(card.Finished),
            () => Assert.True(card.InProgress));
    }

    [Fact]
    public void MatchCommenceDepuisTroisHeures_EstTermineMaisPlusEnCours()
    {
        // Arrange
        var row = new MatchRow { Id = Guid.NewGuid(), StartsAt = Now.AddHours(-3) };

        // Act
        var card = MatchService.ToCard(row, "SM1", Guid.NewGuid(), new Roster([], [], []), null, Now);

        // Assert
        Assert.Multiple(
            () => Assert.True(card.Finished),
            () => Assert.False(card.InProgress));
    }
}

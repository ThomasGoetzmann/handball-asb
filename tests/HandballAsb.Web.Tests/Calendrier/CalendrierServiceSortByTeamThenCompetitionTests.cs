using HandballAsb.Web.Calendrier;

namespace HandballAsb.Web.Tests.Calendrier;

/// <summary>
/// Tests unitaires de <c>CalendrierService.SortByTeamThenCompetition</c> (issue #190) : tri utilisé
/// par les sous-sections "Jour à confirmer" et "À confirmer" pour ordonner leurs Matchs multiples.
/// Pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class CalendrierServiceSortByTeamThenCompetitionTests
{
    private static CalendrierMatchRow Match(string teamName, string competitionLabel) => new(
        MatchId: Guid.NewGuid(),
        StartsAt: null,
        EstimatedWindowStart: null,
        EstimatedWindowEnd: null,
        TeamName: teamName,
        CompetitionLabel: competitionLabel,
        Opponent: "Adversaire",
        IsHome: null,
        Cancelled: false);

    [Fact]
    public void EquipesDifferentes_TrieParNomEquipe()
    {
        // Arrange
        var sm = Match("SM", "SM1");
        var babyHand = Match("BabyHand", "BabyHand");

        // Act
        var sorted = CalendrierService.SortByTeamThenCompetition([sm, babyHand]);

        // Assert
        Assert.Equal(["BabyHand", "SM"], sorted.Select(m => m.TeamName));
    }

    [Fact]
    public void MemeEquipe_TrieParLabelCompetition()
    {
        // Arrange
        var sm2 = Match("SM", "SM2");
        var sm1 = Match("SM", "SM1");

        // Act
        var sorted = CalendrierService.SortByTeamThenCompetition([sm2, sm1]);

        // Assert
        Assert.Equal(["SM1", "SM2"], sorted.Select(m => m.CompetitionLabel));
    }
}

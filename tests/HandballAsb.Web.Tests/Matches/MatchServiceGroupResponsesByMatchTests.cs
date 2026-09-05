using HandballAsb.Web.Matches;
using HandballAsb.Web.Models;

namespace HandballAsb.Web.Tests.Matches;

/// <summary>
/// Tests unitaires de <c>MatchService.GroupResponsesByMatch</c> — pure, aucun accès Supabase,
/// donc testable directement.
/// </summary>
public class MatchServiceGroupResponsesByMatchTests
{
    private static ResponseRow Response(Guid matchId, Guid userId, string value) => new()
    {
        Id = Guid.NewGuid(),
        MatchId = matchId,
        UserId = userId,
        Value = value,
    };

    [Fact]
    public void RegroupeLesReponsesDUnMemeMatchParUtilisateur()
    {
        // Arrange
        var matchId = Guid.NewGuid();
        var joueur = Guid.NewGuid();

        // Act
        var grouped = MatchService.GroupResponsesByMatch([Response(matchId, joueur, "present")]);

        // Assert
        Assert.Equal("present", grouped[matchId][joueur].Value);
    }

    [Fact]
    public void ConserveLIdDeLaReponsePourRetrouverSaSelection()
    {
        // Arrange
        var matchId = Guid.NewGuid();
        var joueur = Guid.NewGuid();
        var response = Response(matchId, joueur, "present");

        // Act
        var grouped = MatchService.GroupResponsesByMatch([response]);

        // Assert
        Assert.Equal(response.Id, grouped[matchId][joueur].ResponseId);
    }

    [Fact]
    public void NeMelangePasLesReponsesDeMatchsDifferents()
    {
        // Arrange
        var match1 = Guid.NewGuid();
        var match2 = Guid.NewGuid();
        var joueur1 = Guid.NewGuid();
        var joueur2 = Guid.NewGuid();

        // Act
        var grouped = MatchService.GroupResponsesByMatch([
            Response(match1, joueur1, "present"),
            Response(match2, joueur2, "absent"),
        ]);

        // Assert
        Assert.Multiple(
            () => Assert.False(grouped[match1].ContainsKey(joueur2)),
            () => Assert.False(grouped[match2].ContainsKey(joueur1)));
    }

    [Fact]
    public void RetourneUnDictionnaireVidePourAucuneReponse()
    {
        // Arrange

        // Act
        var grouped = MatchService.GroupResponsesByMatch([]);

        // Assert
        Assert.Empty(grouped);
    }
}

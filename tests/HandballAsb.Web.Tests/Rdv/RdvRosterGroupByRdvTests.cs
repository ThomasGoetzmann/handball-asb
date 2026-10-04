using HandballAsb.Web.Models;
using HandballAsb.Web.Rdv;

namespace HandballAsb.Web.Tests.Rdv;

/// <summary>
/// Tests unitaires de <c>RdvRoster.GroupByRdv</c> — pure, aucun accès Supabase, donc testable
/// directement. Couvre les deux types de Rdv via le sélecteur d'identifiant.
/// </summary>
public class RdvRosterGroupByRdvTests
{
    private static ResponseRow MatchResponse(Guid matchId, Guid userId, string value) => new()
    {
        Id = Guid.NewGuid(),
        MatchId = matchId,
        UserId = userId,
        Value = value,
    };

    private static ResponseRow TrainingResponse(Guid trainingId, Guid userId, string value) => new()
    {
        Id = Guid.NewGuid(),
        TrainingId = trainingId,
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
        var grouped = RdvRoster.GroupByRdv([MatchResponse(matchId, joueur, "present")], r => r.MatchId!.Value);

        // Assert
        Assert.Equal("present", grouped[matchId][joueur].Value);
    }

    [Fact]
    public void ConserveLIdDeLaReponsePourRetrouverSaSelection()
    {
        // Arrange
        var matchId = Guid.NewGuid();
        var joueur = Guid.NewGuid();
        var response = MatchResponse(matchId, joueur, "present");

        // Act
        var grouped = RdvRoster.GroupByRdv([response], r => r.MatchId!.Value);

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
        var grouped = RdvRoster.GroupByRdv(
            [MatchResponse(match1, joueur1, "present"), MatchResponse(match2, joueur2, "absent")],
            r => r.MatchId!.Value);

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
        var grouped = RdvRoster.GroupByRdv([], r => r.MatchId!.Value);

        // Assert
        Assert.Empty(grouped);
    }

    [Fact]
    public void RegroupeLesReponsesParEntrainementPuisParUtilisateur()
    {
        // Arrange
        var training1 = Guid.NewGuid();
        var training2 = Guid.NewGuid();
        var alice = Guid.NewGuid();
        var bob = Guid.NewGuid();

        // Act
        var grouped = RdvRoster.GroupByRdv(
        [
            TrainingResponse(training1, alice, "present"),
            TrainingResponse(training1, bob, "absent"),
            TrainingResponse(training2, alice, "absent"),
        ], r => r.TrainingId!.Value);

        // Assert
        Assert.Multiple(
            () => Assert.Equal("present", grouped[training1][alice].Value),
            () => Assert.Equal("absent", grouped[training1][bob].Value),
            () => Assert.Equal("absent", grouped[training2][alice].Value),
            () => Assert.False(grouped[training2].ContainsKey(bob)));
    }
}

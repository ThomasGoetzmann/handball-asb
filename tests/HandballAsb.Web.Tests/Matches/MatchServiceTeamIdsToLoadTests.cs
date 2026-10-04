using HandballAsb.Web.Matches;
using HandballAsb.Web.Auth;
using HandballAsb.Web.Trainings;

namespace HandballAsb.Web.Tests.Matches;

/// <summary>
/// Tests unitaires de <c>MatchService.TeamIdsToLoad</c> — Équipes dont on charge les Matchs selon le
/// filtre de Compétition (issue #160). Pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class MatchServiceTeamIdsToLoadTests
{
    private static TeamOption Team(Guid id) => new(id, "Équipe", IsPlayer: true, IsCoachOrAdmin: false);

    [Fact]
    public void SansCompetitionChoisie_ChargeToutesLesEquipesVisibles()
    {
        // Arrange
        var sm = Guid.NewGuid();
        var u18 = Guid.NewGuid();

        // Act
        var ids = MatchService.TeamIdsToLoad([Team(sm), Team(u18)], [], selectedCompetitionId: null);

        // Assert
        Assert.Equal([sm, u18], ids);
    }

    [Fact]
    public void UneCompetitionChoisie_ChargeSeulementSonEquipe()
    {
        // Arrange
        var sm = Guid.NewGuid();
        var u18 = Guid.NewGuid();
        var coupeU18 = new MatchCompetitionOption(Guid.NewGuid(), u18, "Coupe U18");

        // Act
        var ids = MatchService.TeamIdsToLoad([Team(sm), Team(u18)], [coupeU18], coupeU18.CompetitionId);

        // Assert
        Assert.Equal([u18], ids);
    }

    [Fact]
    public void UneCompetitionInconnue_RetombeSurToutesLesEquipesVisibles()
    {
        // Arrange
        var sm = Guid.NewGuid();
        var u18 = Guid.NewGuid();

        // Act
        var ids = MatchService.TeamIdsToLoad([Team(sm), Team(u18)], [], Guid.NewGuid());

        // Assert
        Assert.Equal([sm, u18], ids);
    }
}

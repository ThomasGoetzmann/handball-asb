using HandballAsb.Web.Auth;
using HandballAsb.Web.Trainings;

namespace HandballAsb.Web.Tests.Trainings;

/// <summary>
/// Tests unitaires de <c>TrainingService.TeamIdsToLoad</c> — Équipes dont on charge les
/// Entraînements selon le sélecteur d'Équipe (issue #159). Pure, aucun accès Supabase, donc
/// testable directement.
/// </summary>
public class TrainingServiceTeamIdsToLoadTests
{
    private static TeamOption Team(Guid id) => new(id, "Équipe", IsPlayer: true, IsCoachOrAdmin: false);

    [Fact]
    public void SansEquipeChoisie_ChargeToutesLesEquipesVisibles()
    {
        // Arrange
        var sm = Guid.NewGuid();
        var u18 = Guid.NewGuid();

        // Act
        var ids = TrainingService.TeamIdsToLoad([Team(sm), Team(u18)], selectedTeamId: null);

        // Assert
        Assert.Equal([sm, u18], ids);
    }

    [Fact]
    public void UneEquipeChoisie_ChargeSeulementCetteEquipe()
    {
        // Arrange
        var sm = Guid.NewGuid();
        var u18 = Guid.NewGuid();

        // Act
        var ids = TrainingService.TeamIdsToLoad([Team(sm), Team(u18)], u18);

        // Assert
        Assert.Equal([u18], ids);
    }

    [Fact]
    public void UneEquipeNonVisible_NeChargeRien()
    {
        // Arrange
        var sm = Guid.NewGuid();

        // Act
        var ids = TrainingService.TeamIdsToLoad([Team(sm)], Guid.NewGuid());

        // Assert
        Assert.Empty(ids);
    }
}

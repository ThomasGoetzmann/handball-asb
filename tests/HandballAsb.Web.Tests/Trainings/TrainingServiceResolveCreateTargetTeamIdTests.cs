using HandballAsb.Web.Auth;
using HandballAsb.Web.Trainings;

namespace HandballAsb.Web.Tests.Trainings;

/// <summary>
/// Tests unitaires de <c>TrainingService.ResolveCreateTargetTeamId</c> — quelle Équipe cible le
/// bouton "+ Créer un Entraînement" (issue #159), jamais de repli implicite sur une Équipe non
/// choisie explicitement quand plusieurs sont possibles. Pure, aucun accès Supabase, donc testable
/// directement.
/// </summary>
public class TrainingServiceResolveCreateTargetTeamIdTests
{
    [Fact]
    public void UneSeuleEquipeCoachable_CibleCetteEquipeMemeSansSelection()
    {
        // Arrange
        var teamId = Guid.NewGuid();
        var teams = new[] { new TeamOption(teamId, "SM", IsPlayer: false, IsCoachOrAdmin: true) };

        // Act
        var target = TrainingService.ResolveCreateTargetTeamId(teams, selectedTeamId: null);

        // Assert
        Assert.Equal(teamId, target);
    }

    [Fact]
    public void PlusieursEquipesCoachablesSansSelectionPrecise_NeCibleAucuneEquipe()
    {
        // Arrange
        var teams = new[]
        {
            new TeamOption(Guid.NewGuid(), "-11", IsPlayer: false, IsCoachOrAdmin: true),
            new TeamOption(Guid.NewGuid(), "-13", IsPlayer: false, IsCoachOrAdmin: true),
        };

        // Act
        var target = TrainingService.ResolveCreateTargetTeamId(teams, selectedTeamId: null);

        // Assert
        Assert.Null(target);
    }

    [Fact]
    public void PlusieursEquipesCoachablesAvecSelectionPrecise_CibleLEquipeSelectionnee()
    {
        // Arrange
        var selected = Guid.NewGuid();
        var teams = new[]
        {
            new TeamOption(selected, "-11", IsPlayer: false, IsCoachOrAdmin: true),
            new TeamOption(Guid.NewGuid(), "-13", IsPlayer: false, IsCoachOrAdmin: true),
        };

        // Act
        var target = TrainingService.ResolveCreateTargetTeamId(teams, selectedTeamId: selected);

        // Assert
        Assert.Equal(selected, target);
    }

    [Fact]
    public void EquipeSelectionneeNonCoachable_NeCibleAucuneEquipe()
    {
        // Arrange
        var selected = Guid.NewGuid();
        var teams = new[] { new TeamOption(selected, "-11", IsPlayer: true, IsCoachOrAdmin: false) };

        // Act
        var target = TrainingService.ResolveCreateTargetTeamId(teams, selectedTeamId: selected);

        // Assert
        Assert.Null(target);
    }

    [Fact]
    public void AucuneEquipeCoachable_NeCibleAucuneEquipe()
    {
        // Arrange
        var teams = new[] { new TeamOption(Guid.NewGuid(), "-11", IsPlayer: true, IsCoachOrAdmin: false) };

        // Act
        var target = TrainingService.ResolveCreateTargetTeamId(teams, selectedTeamId: null);

        // Assert
        Assert.Null(target);
    }

    [Fact]
    public void EquipeSelectionneeAbsenteDesEquipes_NeCibleAucuneEquipe()
    {
        // Arrange
        var teams = new[] { new TeamOption(Guid.NewGuid(), "SM", IsPlayer: false, IsCoachOrAdmin: true) };

        // Act
        var target = TrainingService.ResolveCreateTargetTeamId(teams, selectedTeamId: Guid.NewGuid());

        // Assert
        Assert.Null(target);
    }
}

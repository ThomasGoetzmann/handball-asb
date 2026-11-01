using HandballAsb.Web.Matches;
using HandballAsb.Web.Auth;
using HandballAsb.Web.Trainings;

namespace HandballAsb.Web.Tests.Matches;

/// <summary>
/// Tests unitaires de <c>MatchService.ResolveCreateTargetTeamId</c> — quelle Équipe cible le bouton
/// "+ Créer un Match" (issue #160), une fois le filtre par Compétition pris en compte : contrairement
/// à <see cref="TrainingService.ResolveCreateTargetTeamId"/> (Équipe choisie directement), l'Écran
/// Match choisit une Compétition, dont l'Équipe se déduit (une Compétition appartient à exactement
/// une Équipe). Pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class MatchServiceResolveCreateTargetTeamIdTests
{
    [Fact]
    public void UneSeuleEquipeCoachable_SansCompetitionSelectionnee_CibleCetteEquipe()
    {
        // Arrange
        var teamId = Guid.NewGuid();
        var teams = new[] { new TeamOption(teamId, "SM", IsPlayer: false, IsCoachOrAdmin: true) };
        var competitions = new[] { new MatchCompetitionOption(Guid.NewGuid(), teamId, "SM1") };

        // Act
        var target = MatchService.ResolveCreateTargetTeamId(teams, competitions, selectedCompetitionId: null);

        // Assert
        Assert.Equal(teamId, target);
    }

    [Fact]
    public void PlusieursEquipesCoachables_SansCompetitionSelectionnee_NeCibleAucuneEquipe()
    {
        // Arrange — "Tous" (aucune Compétition choisie) reste ambigu dès que plusieurs Équipes sont
        // coachables, même règle que TrainingService.ResolveCreateTargetTeamId.
        var teamA = Guid.NewGuid();
        var teamB = Guid.NewGuid();
        var teams = new[]
        {
            new TeamOption(teamA, "-11", IsPlayer: false, IsCoachOrAdmin: true),
            new TeamOption(teamB, "-13", IsPlayer: false, IsCoachOrAdmin: true),
        };
        var competitions = new[]
        {
            new MatchCompetitionOption(Guid.NewGuid(), teamA, "-11"),
            new MatchCompetitionOption(Guid.NewGuid(), teamB, "-13"),
        };

        // Act
        var target = MatchService.ResolveCreateTargetTeamId(teams, competitions, selectedCompetitionId: null);

        // Assert
        Assert.Null(target);
    }

    [Fact]
    public void CompetitionPrecisePresenteChoisie_CibleLEquipeDeCetteCompetition()
    {
        // Arrange — choisir une Compétition désambiguïse toujours l'Équipe cible, même avec
        // plusieurs Équipes coachables (contrairement au cas "Tous" ci-dessus).
        var teamA = Guid.NewGuid();
        var teamB = Guid.NewGuid();
        var competitionA = Guid.NewGuid();
        var teams = new[]
        {
            new TeamOption(teamA, "-11", IsPlayer: false, IsCoachOrAdmin: true),
            new TeamOption(teamB, "-13", IsPlayer: false, IsCoachOrAdmin: true),
        };
        var competitions = new[]
        {
            new MatchCompetitionOption(competitionA, teamA, "-11"),
            new MatchCompetitionOption(Guid.NewGuid(), teamB, "-13"),
        };

        // Act
        var target = MatchService.ResolveCreateTargetTeamId(teams, competitions, selectedCompetitionId: competitionA);

        // Assert
        Assert.Equal(teamA, target);
    }

    [Fact]
    public void CompetitionSelectionneeDUneEquipeNonCoachable_NeCibleAucuneEquipe()
    {
        // Arrange
        var teamId = Guid.NewGuid();
        var competitionId = Guid.NewGuid();
        var teams = new[] { new TeamOption(teamId, "SM", IsPlayer: true, IsCoachOrAdmin: false) };
        var competitions = new[] { new MatchCompetitionOption(competitionId, teamId, "SM1") };

        // Act
        var target = MatchService.ResolveCreateTargetTeamId(teams, competitions, selectedCompetitionId: competitionId);

        // Assert
        Assert.Null(target);
    }

    [Fact]
    public void CompetitionSelectionneeIntrouvable_NeCibleAucuneEquipe()
    {
        // Arrange — id de Compétition qui ne correspond à aucune option connue (ex. filtre devenu
        // obsolète après un rechargement des Compétitions visibles).
        var teamId = Guid.NewGuid();
        var teams = new[] { new TeamOption(teamId, "SM", IsPlayer: false, IsCoachOrAdmin: true) };
        var competitions = new[] { new MatchCompetitionOption(Guid.NewGuid(), teamId, "SM1") };

        // Act
        var target = MatchService.ResolveCreateTargetTeamId(teams, competitions, selectedCompetitionId: Guid.NewGuid());

        // Assert
        Assert.Null(target);
    }

    [Fact]
    public void CompetitionDontLEquipeEstAbsenteDesEquipes_NeCibleAucuneEquipe()
    {
        // Arrange
        var competitionId = Guid.NewGuid();
        var teams = new[] { new TeamOption(Guid.NewGuid(), "SM", IsPlayer: false, IsCoachOrAdmin: true) };
        var competitions = new[] { new MatchCompetitionOption(competitionId, Guid.NewGuid(), "SM1") };

        // Act
        var target = MatchService.ResolveCreateTargetTeamId(teams, competitions, competitionId);

        // Assert
        Assert.Null(target);
    }
}

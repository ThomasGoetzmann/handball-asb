using HandballAsb.Web.Models;
using HandballAsb.Web.Profile;

namespace HandballAsb.Web.Tests.Profile;

/// <summary>
/// Tests unitaires de <c>ProfileService.BuildMembershipRows</c> (spec #56 : tableau des Adhésions
/// actives) — pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class ProfileServiceBuildMembershipRowsTests
{
    private static readonly Guid PlayerRoleId = Guid.NewGuid();
    private static readonly Guid CoachRoleId = Guid.NewGuid();
    private static readonly Dictionary<Guid, string> RoleNameById = new()
    {
        [PlayerRoleId] = "player",
        [CoachRoleId] = "coach",
    };

    private static MembershipRow Membership(Guid teamId, Guid roleId, DateTime? endDate = null) => new()
    {
        Id = Guid.NewGuid(),
        TeamId = teamId,
        RoleId = roleId,
        EndDate = endDate,
    };

    [Fact]
    public void AdhesionJoueurSeuleCocheUniquementLaColonneJoueur()
    {
        // Arrange
        var teamId = Guid.NewGuid();
        var teamNameById = new Dictionary<Guid, string> { [teamId] = "SM" };

        // Act
        var rows = ProfileService.BuildMembershipRows([Membership(teamId, PlayerRoleId)], teamNameById, RoleNameById);

        // Assert
        var row = Assert.Single(rows);
        Assert.Equal(("SM", true, false), (row.TeamName, row.IsPlayer, row.IsCoach));
    }

    [Fact]
    public void JoueurEntraineurSurLaMemeEquipeCocheLesDeuxColonnes()
    {
        // Arrange : joueur-entraîneur — deux Adhésions distinctes sur la même Équipe (CONTEXT.md).
        var teamId = Guid.NewGuid();
        var teamNameById = new Dictionary<Guid, string> { [teamId] = "SM" };

        // Act
        var rows = ProfileService.BuildMembershipRows(
            [Membership(teamId, PlayerRoleId), Membership(teamId, CoachRoleId)], teamNameById, RoleNameById);

        // Assert
        var row = Assert.Single(rows);
        Assert.True(row is { IsPlayer: true, IsCoach: true });
    }

    [Fact]
    public void AdhesionAvecEndDatePasseeNApparaitPas()
    {
        // Arrange : Adhésion terminée (retrait explicite, CONTEXT.md) — pas une Adhésion active.
        var teamId = Guid.NewGuid();
        var teamNameById = new Dictionary<Guid, string> { [teamId] = "SM" };

        // Act
        var rows = ProfileService.BuildMembershipRows(
            [Membership(teamId, PlayerRoleId, DateTime.UtcNow.AddDays(-1))], teamNameById, RoleNameById);

        // Assert
        Assert.Empty(rows);
    }

    [Fact]
    public void TrieLesEquipesParNom()
    {
        // Arrange
        var sm = Guid.NewGuid();
        var moins11 = Guid.NewGuid();
        var teamNameById = new Dictionary<Guid, string> { [sm] = "SM", [moins11] = "-11" };

        // Act
        var rows = ProfileService.BuildMembershipRows(
            [Membership(sm, PlayerRoleId), Membership(moins11, PlayerRoleId)], teamNameById, RoleNameById);

        // Assert
        Assert.Equal(["-11", "SM"], rows.Select(r => r.TeamName));
    }
}

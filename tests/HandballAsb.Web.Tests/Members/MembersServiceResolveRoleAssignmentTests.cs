using HandballAsb.Web.Members;
using HandballAsb.Web.Models;

namespace HandballAsb.Web.Tests.Members;

/// <summary>
/// Tests unitaires de <c>MembersService.ResolveRoleAssignment</c> (issue #75 : case à cocher de la
/// matrice Gestion d'équipes) — pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class MembersServiceResolveRoleAssignmentTests
{
    private static MembershipRow Membership(Guid userId, Guid teamId, string role, DateTime? endDate = null) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        TeamId = teamId,
        Role = role,
        EndDate = endDate,
    };

    [Fact]
    public void CocherUnRoleSansAdhesionExistanteInsereUneNouvelleLigne()
    {
        // Arrange
        var teamId = Guid.NewGuid();

        // Act
        var decision = MembersService.ResolveRoleAssignment([], teamId, "player", isChecked: true);

        // Assert
        Assert.Equal((RoleAssignmentAction.Insert, (Guid?)null), (decision.Action, decision.MembershipId));
    }

    [Fact]
    public void CocherUnRoleDejaActifNeFaitRien()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var teamId = Guid.NewGuid();
        var existing = Membership(userId, teamId, "player");

        // Act
        var decision = MembersService.ResolveRoleAssignment([existing], teamId, "player", isChecked: true);

        // Assert
        Assert.Equal(RoleAssignmentAction.NoOp, decision.Action);
    }

    [Fact]
    public void CocherUnRoleRetireReouvreLAdhesionExistante()
    {
        // Arrange : Adhésion déjà retirée (end_date renseignée) — jamais de nouvelle ligne pour
        // un même triplet user_id/team_id/role (contrainte unique, spec #75).
        var userId = Guid.NewGuid();
        var teamId = Guid.NewGuid();
        var existing = Membership(userId, teamId, "player", DateTime.UtcNow.AddDays(-1));

        // Act
        var decision = MembersService.ResolveRoleAssignment([existing], teamId, "player", isChecked: true);

        // Assert
        Assert.Equal((RoleAssignmentAction.Reopen, existing.Id), (decision.Action, decision.MembershipId));
    }

    [Fact]
    public void DecocherUnRoleActifRetireLAdhesion()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var teamId = Guid.NewGuid();
        var existing = Membership(userId, teamId, "player");

        // Act
        var decision = MembersService.ResolveRoleAssignment([existing], teamId, "player", isChecked: false);

        // Assert
        Assert.Equal((RoleAssignmentAction.Remove, existing.Id), (decision.Action, decision.MembershipId));
    }

    [Fact]
    public void DecocherUnRoleDejaAbsentNeFaitRien()
    {
        // Arrange
        var teamId = Guid.NewGuid();

        // Act
        var decision = MembersService.ResolveRoleAssignment([], teamId, "player", isChecked: false);

        // Assert
        Assert.Equal(RoleAssignmentAction.NoOp, decision.Action);
    }
}

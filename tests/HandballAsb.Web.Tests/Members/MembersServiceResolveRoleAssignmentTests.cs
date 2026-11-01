using HandballAsb.Web.Members;
using HandballAsb.Web.Models;

namespace HandballAsb.Web.Tests.Members;

/// <summary>
/// Tests unitaires de <c>MembersService.ResolveRoleAssignment</c> (issue #75 : case à cocher de la
/// matrice Gestion d'équipes) — pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class MembersServiceResolveRoleAssignmentTests
{
    private static readonly Guid PlayerRoleId = Guid.NewGuid();

    private static MembershipRow Membership(Guid userId, Guid teamId, Guid roleId, DateTime? endDate = null) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        TeamId = teamId,
        RoleId = roleId,
        EndDate = endDate,
    };

    [Fact]
    public void CocherUnRoleSansAdhesionExistanteInsereUneNouvelleLigne()
    {
        // Arrange
        var teamId = Guid.NewGuid();

        // Act
        var decision = MembersService.ResolveRoleAssignment([], teamId, PlayerRoleId, isChecked: true);

        // Assert
        Assert.Equal((RoleAssignmentAction.Insert, (Guid?)null), (decision.Action, decision.MembershipId));
    }

    [Fact]
    public void CocherUnRoleDejaActifNeFaitRien()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var teamId = Guid.NewGuid();
        var existing = Membership(userId, teamId, PlayerRoleId);

        // Act
        var decision = MembersService.ResolveRoleAssignment([existing], teamId, PlayerRoleId, isChecked: true);

        // Assert
        Assert.Equal(RoleAssignmentAction.NoOp, decision.Action);
    }

    [Fact]
    public void CocherUnRoleRetireReouvreLAdhesionExistante()
    {
        // Arrange : Adhésion déjà retirée (end_date renseignée) — jamais de nouvelle ligne pour
        // un même triplet user_id/team_id/role_id (contrainte unique, spec #75).
        var userId = Guid.NewGuid();
        var teamId = Guid.NewGuid();
        var existing = Membership(userId, teamId, PlayerRoleId, DateTime.UtcNow.AddDays(-1));

        // Act
        var decision = MembersService.ResolveRoleAssignment([existing], teamId, PlayerRoleId, isChecked: true);

        // Assert
        Assert.Equal((RoleAssignmentAction.Reopen, existing.Id), (decision.Action, decision.MembershipId));
    }

    [Fact]
    public void DecocherUnRoleActifRetireLAdhesion()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var teamId = Guid.NewGuid();
        var existing = Membership(userId, teamId, PlayerRoleId);

        // Act
        var decision = MembersService.ResolveRoleAssignment([existing], teamId, PlayerRoleId, isChecked: false);

        // Assert
        Assert.Equal((RoleAssignmentAction.Remove, existing.Id), (decision.Action, decision.MembershipId));
    }

    [Fact]
    public void DecocherUnRoleDejaAbsentNeFaitRien()
    {
        // Arrange
        var teamId = Guid.NewGuid();

        // Act
        var decision = MembersService.ResolveRoleAssignment([], teamId, PlayerRoleId, isChecked: false);

        // Assert
        Assert.Equal(RoleAssignmentAction.NoOp, decision.Action);
    }

    [Fact]
    public void CocherUnRoleDontSeulUneAutreEquipeOuUnAutreRoleExisteInsereUneNouvelleLigne()
    {
        // Arrange : ni l'Adhésion d'une autre Équipe (même Rôle) ni celle d'un autre Rôle (même Équipe)
        // ne correspondent au triplet cherché.
        var userId = Guid.NewGuid();
        var teamId = Guid.NewGuid();
        var otherRoleId = Guid.NewGuid();
        var memberships = new[]
        {
            Membership(userId, Guid.NewGuid(), PlayerRoleId),
            Membership(userId, teamId, otherRoleId),
        };

        // Act
        var decision = MembersService.ResolveRoleAssignment(memberships, teamId, PlayerRoleId, isChecked: true);

        // Assert
        Assert.Equal(RoleAssignmentAction.Insert, decision.Action);
    }
}

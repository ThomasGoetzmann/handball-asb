using HandballAsb.Web.Members;
using HandballAsb.Web.Models;

namespace HandballAsb.Web.Tests.Members;

/// <summary>
/// Tests unitaires de <c>MembersService.ResolveGlobalRoleAssignment</c> (écriture directe sur
/// `user_role`, issue #179/#181 : puce Rôle global Bénévole/Responsable des parcours Inscrire et
/// fiche Membre) — pure, aucun accès Supabase, donc testable directement. Contrairement à
/// <see cref="MembersServiceResolveRoleAssignmentTests"/> (membership), `user_role` n'a pas de
/// notion de réouverture (pas de end_date) : une ligne existe ou non.
/// </summary>
public class MembersServiceResolveGlobalRoleAssignmentTests
{
    private static readonly Guid ManagerRoleId = Guid.NewGuid();

    private static UserRoleRow UserRole(Guid userId, Guid roleId) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        RoleId = roleId,
    };

    [Fact]
    public void CocherUnRoleGlobalSansLigneExistanteInsereUneNouvelleLigne()
    {
        // Act
        var decision = MembersService.ResolveGlobalRoleAssignment([], ManagerRoleId, isChecked: true);

        // Assert
        Assert.Equal((GlobalRoleAssignmentAction.Insert, (Guid?)null), (decision.Action, decision.UserRoleId));
    }

    [Fact]
    public void CocherUnRoleGlobalDejaPresentNeFaitRien()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var existing = UserRole(userId, ManagerRoleId);

        // Act
        var decision = MembersService.ResolveGlobalRoleAssignment([existing], ManagerRoleId, isChecked: true);

        // Assert
        Assert.Equal(GlobalRoleAssignmentAction.NoOp, decision.Action);
    }

    [Fact]
    public void DecocherUnRoleGlobalPresentLeSupprime()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var existing = UserRole(userId, ManagerRoleId);

        // Act
        var decision = MembersService.ResolveGlobalRoleAssignment([existing], ManagerRoleId, isChecked: false);

        // Assert
        Assert.Equal((GlobalRoleAssignmentAction.Delete, existing.Id), (decision.Action, decision.UserRoleId));
    }

    [Fact]
    public void DecocherUnRoleGlobalDejaAbsentNeFaitRien()
    {
        // Act
        var decision = MembersService.ResolveGlobalRoleAssignment([], ManagerRoleId, isChecked: false);

        // Assert
        Assert.Equal(GlobalRoleAssignmentAction.NoOp, decision.Action);
    }
}

using HandballAsb.Web.Members;
using HandballAsb.Web.Models;

namespace HandballAsb.Web.Tests.Members;

/// <summary>
/// Tests unitaires de <c>MembersService.BuildMemberRows</c> (issue #75 : matrice Utilisateur ×
/// Équipe × Rôle) — pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class MembersServiceBuildMemberRowsTests
{
    private static readonly Guid PlayerRoleId = Guid.NewGuid();
    private static readonly Guid CoachRoleId = Guid.NewGuid();
    private static readonly RoleRow[] Roles =
    [
        new() { Id = PlayerRoleId, Name = "player", ScopeType = "equipe" },
        new() { Id = CoachRoleId, Name = "coach", ScopeType = "equipe" },
    ];
    private static readonly HashSet<Guid> NoAdmins = [];

    private static UserRow User(string displayName, bool blocked = false) => new()
    {
        Id = Guid.NewGuid(),
        DisplayName = displayName,
        Blocked = blocked,
    };

    private static MembershipRow Membership(Guid userId, Guid teamId, Guid roleId, DateTime? endDate = null) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        TeamId = teamId,
        RoleId = roleId,
        EndDate = endDate,
    };

    [Fact]
    public void UneEquipeProduitUnePaireDeColonnesJoueurEntraineur()
    {
        // Arrange
        var user = User("Jojo");
        var teamId = Guid.NewGuid();
        var teams = new[] { new TeamRow { Id = teamId, Name = "SM" } };

        // Act
        var rows = MembersService.BuildMemberRows(
            [user], [Membership(user.Id, teamId, PlayerRoleId)], teams, Roles, NoAdmins);

        // Assert
        var row = Assert.Single(rows);
        var cell = Assert.Single(row.TeamRoles);
        Assert.Equal(("SM", true, false), (cell.TeamName, cell.IsPlayer, cell.IsCoach));
    }

    [Fact]
    public void JoueurEntraineurSurLaMemeEquipeCocheLesDeuxColonnes()
    {
        // Arrange : joueur-entraîneur — deux Adhésions distinctes sur la même Équipe (CONTEXT.md).
        var user = User("Jojo");
        var teamId = Guid.NewGuid();
        var teams = new[] { new TeamRow { Id = teamId, Name = "SM" } };

        // Act
        var rows = MembersService.BuildMemberRows(
            [user],
            [Membership(user.Id, teamId, PlayerRoleId), Membership(user.Id, teamId, CoachRoleId)],
            teams, Roles, NoAdmins);

        // Assert
        var cell = Assert.Single(Assert.Single(rows).TeamRoles);
        Assert.True(cell is { IsPlayer: true, IsCoach: true });
    }

    [Fact]
    public void AdhesionAvecEndDatePasseeNeCocheAucuneColonne()
    {
        // Arrange : Adhésion retirée (end_date renseignée) — le Rôle a été retiré.
        var user = User("Jojo");
        var teamId = Guid.NewGuid();
        var teams = new[] { new TeamRow { Id = teamId, Name = "SM" } };

        // Act
        var rows = MembersService.BuildMemberRows(
            [user], [Membership(user.Id, teamId, PlayerRoleId, DateTime.UtcNow.AddDays(-1))], teams, Roles, NoAdmins);

        // Assert
        var cell = Assert.Single(Assert.Single(rows).TeamRoles);
        Assert.True(cell is { IsPlayer: false, IsCoach: false });
    }

    [Fact]
    public void UnUtilisateurSansAdhesionApparaitAvecToutesLesColonnesDecochees()
    {
        // Arrange : Utilisateur tout juste créé (spec #75 — sans aucune Adhésion à la création).
        var user = User("Nouvelle Recrue");
        var teamId = Guid.NewGuid();
        var teams = new[] { new TeamRow { Id = teamId, Name = "SM" } };

        // Act
        var rows = MembersService.BuildMemberRows([user], [], teams, Roles, NoAdmins);

        // Assert
        var cell = Assert.Single(Assert.Single(rows).TeamRoles);
        Assert.True(cell is { IsPlayer: false, IsCoach: false });
    }

    [Fact]
    public void PlusieursUtilisateursSontTriesParNomAffiche()
    {
        // Arrange
        var zoe = User("Zoé");
        var alex = User("Alex");
        var teamId = Guid.NewGuid();
        var teams = new[] { new TeamRow { Id = teamId, Name = "SM" } };

        // Act
        var rows = MembersService.BuildMemberRows([zoe, alex], [], teams, Roles, NoAdmins);

        // Assert
        Assert.Equal(["Alex", "Zoé"], rows.Select(r => r.DisplayName));
    }

    [Fact]
    public void UnUtilisateurDansAdminUserIdsEstMarqueAdmin()
    {
        // Arrange : Rôle Admin porté par `user_role` (issue #155/RBAC), plus par `user.is_admin`.
        var admin = User("Admin");
        var teams = Array.Empty<TeamRow>();

        // Act
        var rows = MembersService.BuildMemberRows([admin], [], teams, Roles, new HashSet<Guid> { admin.Id });

        // Assert
        Assert.True(Assert.Single(rows).IsAdmin);
    }
}

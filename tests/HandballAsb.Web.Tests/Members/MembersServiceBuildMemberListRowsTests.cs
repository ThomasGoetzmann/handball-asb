using HandballAsb.Web.Members;
using HandballAsb.Web.Models;

namespace HandballAsb.Web.Tests.Members;

/// <summary>
/// Tests unitaires de <c>MembersService.BuildMemberListRows</c> (issue #180 : écran Membres,
/// liste en lecture seule) — pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class MembersServiceBuildMemberListRowsTests
{
    private static readonly Guid PlayerRoleId = Guid.NewGuid();
    private static readonly Guid CoachRoleId = Guid.NewGuid();
    private static readonly Guid VolunteerRoleId = Guid.NewGuid();
    private static readonly Guid ManagerRoleId = Guid.NewGuid();
    private static readonly Guid AdminRoleId = Guid.NewGuid();
    private static readonly RoleRow[] Roles =
    [
        new() { Id = PlayerRoleId, Name = "player", ScopeType = "equipe" },
        new() { Id = CoachRoleId, Name = "coach", ScopeType = "equipe" },
        new() { Id = VolunteerRoleId, Name = "volunteer", ScopeType = "club" },
        new() { Id = ManagerRoleId, Name = "manager", ScopeType = "club" },
        new() { Id = AdminRoleId, Name = "admin", ScopeType = "club" },
    ];

    private static UserRow User(string displayName) => new() { Id = Guid.NewGuid(), DisplayName = displayName };

    private static MembershipRow Membership(Guid userId, Guid teamId, Guid roleId, DateTime? endDate = null) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        TeamId = teamId,
        RoleId = roleId,
        EndDate = endDate,
    };

    private static UserRoleRow UserRole(Guid userId, Guid roleId) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        RoleId = roleId,
    };

    [Fact]
    public void UnUtilisateurSansAdhesionNiRoleGlobalNAAucunBadgeEtAucuneColonneCochee()
    {
        // Arrange
        var user = User("Jojo");
        var teamId = Guid.NewGuid();
        var teams = new[] { new TeamRow { Id = teamId, Name = "SM" } };

        // Act
        var rows = MembersService.BuildMemberListRows([user], [], teams, Roles, []);

        // Assert
        var row = Assert.Single(rows);
        Assert.True(row is { IsAdmin: false, IsManager: false, IsVolunteer: false, Blocked: false });
        var cell = Assert.Single(row.TeamRoles);
        Assert.True(cell is { TeamName: "SM", IsPlayer: false, IsCoach: false });
    }

    [Fact]
    public void UnUtilisateurBloqueReporteLeFlagBlocked()
    {
        // Arrange : Blocage (issue #181, fiche Membre) — porté par `user.blocked`, indépendant des Rôles.
        var user = User("Jojo");
        user.Blocked = true;

        // Act
        var rows = MembersService.BuildMemberListRows([user], [], [], Roles, []);

        // Assert
        Assert.True(Assert.Single(rows).Blocked);
    }

    [Fact]
    public void UneAdhesionJoueurActiveCocheLaColonneJoueurDeSonEquipe()
    {
        // Arrange
        var user = User("Jojo");
        var teamId = Guid.NewGuid();
        var teams = new[] { new TeamRow { Id = teamId, Name = "SM" } };

        // Act
        var rows = MembersService.BuildMemberListRows(
            [user], [Membership(user.Id, teamId, PlayerRoleId)], teams, Roles, []);

        // Assert
        var cell = Assert.Single(Assert.Single(rows).TeamRoles);
        Assert.True(cell is { IsPlayer: true, IsCoach: false });
    }

    [Fact]
    public void UnRoleGlobalAdminDansUserRoleMarqueLaLigneAdmin()
    {
        // Arrange : Rôle global Admin porté par `user_role` (issue #155/RBAC), jamais un booléen `user.is_admin`.
        var admin = User("Admin");

        // Act
        var rows = MembersService.BuildMemberListRows([admin], [], [], Roles, [UserRole(admin.Id, AdminRoleId)]);

        // Assert
        Assert.True(Assert.Single(rows).IsAdmin);
    }

    [Fact]
    public void UnRoleGlobalResponsableDansUserRoleMarqueLaLigneResponsable()
    {
        // Arrange
        var manager = User("Responsable");

        // Act
        var rows = MembersService.BuildMemberListRows([manager], [], [], Roles, [UserRole(manager.Id, ManagerRoleId)]);

        // Assert
        Assert.True(Assert.Single(rows).IsManager);
    }

    [Fact]
    public void UnRoleGlobalBenevoleDansUserRoleMarqueLaLigneBenevole()
    {
        // Arrange
        var volunteer = User("Bénévole");

        // Act
        var rows = MembersService.BuildMemberListRows([volunteer], [], [], Roles, [UserRole(volunteer.Id, VolunteerRoleId)]);

        // Assert
        Assert.True(Assert.Single(rows).IsVolunteer);
    }

    [Fact]
    public void PlusieursUtilisateursSontTriesParNomAffiche()
    {
        // Arrange
        var zoe = User("Zoé");
        var alex = User("Alex");

        // Act
        var rows = MembersService.BuildMemberListRows([zoe, alex], [], [], Roles, []);

        // Assert
        Assert.Equal(["Alex", "Zoé"], rows.Select(r => r.DisplayName));
    }

    [Fact]
    public void LesColonnesEquipeSontTrieesParNomDEquipe()
    {
        // Arrange
        var user = User("Jojo");
        var teams = new[] { new TeamRow { Id = Guid.NewGuid(), Name = "SM" }, new TeamRow { Id = Guid.NewGuid(), Name = "-11" } };

        // Act
        var rows = MembersService.BuildMemberListRows([user], [], teams, Roles, []);

        // Assert
        Assert.Equal(["-11", "SM"], Assert.Single(rows).TeamRoles.Select(c => c.TeamName));
    }

    [Fact]
    public void UnEntraineurActifCocheLaColonneEntraineurSeulement()
    {
        // Arrange
        var user = User("Jojo");
        var teamId = Guid.NewGuid();
        var teams = new[] { new TeamRow { Id = teamId, Name = "SM" } };
        var memberships = new[] { Membership(user.Id, teamId, CoachRoleId) };

        // Act
        var rows = MembersService.BuildMemberListRows([user], memberships, teams, Roles, []);

        // Assert
        var cell = Assert.Single(Assert.Single(rows).TeamRoles);
        Assert.True(cell is { IsPlayer: false, IsCoach: true });
    }

    [Fact]
    public void IgnoreLesAdhesionsTermineesEtCellesDesAutresUtilisateurs()
    {
        // Arrange : Jojo a une Adhésion terminée ; l'Adhésion active appartient à Zoé.
        var jojo = User("Jojo");
        var zoe = User("Zoé");
        var teamId = Guid.NewGuid();
        var teams = new[] { new TeamRow { Id = teamId, Name = "SM" } };
        var memberships = new[]
        {
            Membership(jojo.Id, teamId, PlayerRoleId, endDate: new DateTime(2026, 6, 30)),
            Membership(zoe.Id, teamId, CoachRoleId),
        };

        // Act
        var rows = MembersService.BuildMemberListRows([jojo, zoe], memberships, teams, Roles, []);

        // Assert
        var jojoCell = Assert.Single(rows.Single(r => r.DisplayName == "Jojo").TeamRoles);
        Assert.True(jojoCell is { IsPlayer: false, IsCoach: false });
    }
}

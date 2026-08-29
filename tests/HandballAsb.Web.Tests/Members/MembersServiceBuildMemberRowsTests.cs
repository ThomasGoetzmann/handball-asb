using HandballAsb.Web.Members;
using HandballAsb.Web.Models;

namespace HandballAsb.Web.Tests.Members;

/// <summary>
/// Tests unitaires de <c>MembersService.BuildMemberRows</c> (issue #75 : matrice Utilisateur ×
/// Équipe × Rôle) — pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class MembersServiceBuildMemberRowsTests
{
    private static UserRow User(string displayName, bool isAdmin = false, bool blocked = false) => new()
    {
        Id = Guid.NewGuid(),
        DisplayName = displayName,
        IsAdmin = isAdmin,
        Blocked = blocked,
    };

    private static MembershipRow Membership(Guid userId, Guid teamId, string role, DateTime? endDate = null) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        TeamId = teamId,
        Role = role,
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
            [user], [Membership(user.Id, teamId, "player")], teams);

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
            [user], [Membership(user.Id, teamId, "player"), Membership(user.Id, teamId, "coach")], teams);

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
            [user], [Membership(user.Id, teamId, "player", DateTime.UtcNow.AddDays(-1))], teams);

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
        var rows = MembersService.BuildMemberRows([user], [], teams);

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
        var rows = MembersService.BuildMemberRows([zoe, alex], [], teams);

        // Assert
        Assert.Equal(["Alex", "Zoé"], rows.Select(r => r.DisplayName));
    }
}

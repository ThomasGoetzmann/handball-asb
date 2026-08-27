using HandballAsb.Web.Models;
using HandballAsb.Web.Profile;

namespace HandballAsb.Web.Tests.Profile;

/// <summary>
/// Tests unitaires de <c>ProfileService.BuildMembershipRows</c> (spec #56 : tableau des Adhésions
/// actives) — pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class ProfileServiceBuildMembershipRowsTests
{
    private static MembershipRow Membership(Guid teamId, string role, DateTime? endDate = null) => new()
    {
        Id = Guid.NewGuid(),
        TeamId = teamId,
        Role = role,
        EndDate = endDate,
    };

    [Fact]
    public void AdhesionJoueurSeuleCocheUniquementLaColonneJoueur()
    {
        // Arrange
        var teamId = Guid.NewGuid();
        var teamNameById = new Dictionary<Guid, string> { [teamId] = "SM" };

        // Act
        var rows = ProfileService.BuildMembershipRows([Membership(teamId, "player")], teamNameById);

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
            [Membership(teamId, "player"), Membership(teamId, "coach")], teamNameById);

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
            [Membership(teamId, "player", DateTime.UtcNow.AddDays(-1))], teamNameById);

        // Assert
        Assert.Empty(rows);
    }
}

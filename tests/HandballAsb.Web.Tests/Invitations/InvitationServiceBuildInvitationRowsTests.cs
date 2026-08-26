using HandballAsb.Web.Invitations;

namespace HandballAsb.Web.Tests.Invitations;

/// <summary>
/// Tests unitaires de <c>InvitationService.BuildInvitationRows</c> (spec §5.1 étape 1) —
/// pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class InvitationServiceBuildInvitationRowsTests
{
    [Fact]
    public void UnSeulCoupleProduitUneSeuleLigne()
    {
        // Arrange
        var teamId = Guid.NewGuid();

        // Act
        var rows = InvitationService.BuildInvitationRows("joueur@example.com", "Jojo", [(teamId, "player")]);

        // Assert
        var row = Assert.Single(rows);
        Assert.Equal(("joueur@example.com", teamId, "player", "Jojo", "pending"),
            (row.Email, row.TeamId, row.Role, row.InvitedDisplayName, row.Status));
    }

    [Fact]
    public void PlusieursCouplesProduisentUneLigneParCouple()
    {
        // Arrange : ex. spec §5.1 — Joueur SM1 + Entraîneur SM2, un seul formulaire.
        var sm1 = Guid.NewGuid();
        var sm2 = Guid.NewGuid();

        // Act
        var rows = InvitationService.BuildInvitationRows(
            "polyvalent@example.com", "Alex", [(sm1, "player"), (sm2, "coach")]);

        // Assert
        Assert.Equal([(sm1, "player"), (sm2, "coach")], rows.Select(r => (r.TeamId, r.Role)));
    }
}

using HandballAsb.Web.Members;

namespace HandballAsb.Web.Tests.Members;

/// <summary>
/// Tests unitaires de <c>MembersService.FilterForViewer</c> (garde-fou écran Gestion d'équipes :
/// un Utilisateur Bloqué disparaît de la vue Entraîneur) — pure, aucun accès Supabase.
/// </summary>
public class MembersServiceFilterForViewerTests
{
    private static MemberRow Row(string displayName, bool blocked = false) =>
        new(Guid.NewGuid(), displayName, IsAdmin: false, blocked, TeamRoles: []);

    [Fact]
    public void EntraineurNeVoitPasLesUtilisateursBloques()
    {
        // Arrange
        var members = new[] { Row("Jojo"), Row("Recrue fantôme", blocked: true) };

        // Act
        var visible = MembersService.FilterForViewer(members, canManageUsers: false);

        // Assert
        Assert.Equal(["Jojo"], visible.Select(m => m.DisplayName));
    }

    [Fact]
    public void AdminVoitAussiLesUtilisateursBloques()
    {
        // Arrange
        var members = new[] { Row("Jojo"), Row("Recrue fantôme", blocked: true) };

        // Act
        var visible = MembersService.FilterForViewer(members, canManageUsers: true);

        // Assert
        Assert.Equal(["Jojo", "Recrue fantôme"], visible.Select(m => m.DisplayName));
    }
}

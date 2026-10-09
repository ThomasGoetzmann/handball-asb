using HandballAsb.Web.Auth;
using HandballAsb.Web.Pages;

namespace HandballAsb.Web.Tests.Ui;

/// <summary>Garde de la page Membres, réservée à gerer_utilisateurs (issue #180).</summary>
public sealed class MembersListPageTests : ComponentTestContext
{
    [Fact]
    public void AccesDirectParUnEntraineur_RedirigeVersLAccueil()
    {
        // Arrange : l'Entraîneur a perdu gerer_utilisateurs (issue #179).
        SignIn(hasMembership: true, Permissions.GererRdv, Permissions.RenseignerPresence);
        Navigation.NavigateTo("/membres");

        // Act
        Render<MembersList>();

        // Assert
        Assert.Equal("http://localhost/", Navigation.Uri);
    }
}

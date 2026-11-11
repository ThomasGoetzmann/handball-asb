using HandballAsb.Web.Auth;
using HandballAsb.Web.Device;
using HandballAsb.Web.Home;
using HomePage = HandballAsb.Web.Pages.Home;

namespace HandballAsb.Web.Tests.Ui;

/// <summary>Redirection de « / » selon la page d'accueil choisie (issue #70).</summary>
public sealed class HomePageTests : ComponentTestContext
{
    [Fact]
    public void AvecLaPreferenceMatch_RedirigeVersLesMatchs()
    {
        // Arrange
        SignIn(hasMembership: true, Permissions.RenseignerPresence);
        new DevicePreferences(DeviceStorage).HomeView = HomeViewPreference.Matches;

        // Act
        Render<HomePage>();

        // Assert
        Assert.Equal("http://localhost/matchs", Navigation.Uri);
    }

    [Fact]
    public void SansAdhesion_RedirigeVersLeCalendrier()
    {
        // Arrange : Bénévole pur, sans Équipe (issue #191).
        SignIn(hasMembership: false);

        // Act
        Render<HomePage>();

        // Assert
        Assert.Equal("http://localhost/calendrier", Navigation.Uri);
    }

    [Fact]
    public void Anonyme_RedirigeVersLaConnexion()
    {
        // Arrange
        AuthSession.Current = new AuthSessionState.Anonymous();

        // Act
        Render<HomePage>();

        // Assert
        Assert.Equal("http://localhost/login", Navigation.Uri);
    }

    [Fact]
    public void SessionEnChargement_NeRedirigePas()
    {
        // Arrange : FakeAuthSession démarre en Loading.

        // Act
        Render<HomePage>();

        // Assert
        Assert.Equal("http://localhost/", Navigation.Uri);
    }
}

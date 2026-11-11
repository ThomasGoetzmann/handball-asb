using HandballAsb.Web.Auth;
using NotFoundPage = HandballAsb.Web.Pages.NotFound;

namespace HandballAsb.Web.Tests.Ui;

/// <summary>Redirection de la page introuvable selon l'état de la session (issue #74).</summary>
public sealed class NotFoundPageTests : ComponentTestContext
{
    [Fact]
    public void Connecte_RedirigeVersLesEntrainements()
    {
        // Arrange
        SignIn(hasMembership: true);

        // Act
        Render<NotFoundPage>();

        // Assert
        Assert.Equal("http://localhost/entrainements", Navigation.Uri);
    }

    [Fact]
    public void Anonyme_RedirigeVersLaConnexion()
    {
        // Arrange
        AuthSession.Current = new AuthSessionState.Anonymous();

        // Act
        Render<NotFoundPage>();

        // Assert
        Assert.Equal("http://localhost/login", Navigation.Uri);
    }

    [Fact]
    public void SessionEnChargement_NeRedirigePas()
    {
        // Arrange : FakeAuthSession démarre en Loading.

        // Act
        Render<NotFoundPage>();

        // Assert
        Assert.Equal("http://localhost/", Navigation.Uri);
    }
}

using Bunit;
using HandballAsb.Web.Auth;
using HandballAsb.Web.Pages;

namespace HandballAsb.Web.Tests.Ui;

/// <summary>Page À propos (issue #115).</summary>
public sealed class AboutPageTests : ComponentTestContext
{
    [Fact]
    public void SansBuildInfo_AfficheLaVersionDev()
    {
        // Arrange : build-info.json n'est généré que par le workflow de déploiement (issue #106).
        SignIn(hasMembership: true, Permissions.RenseignerPresence);

        // Act
        var cut = Render<About>();

        // Assert
        cut.WaitForAssertion(() => Assert.Equal("commit : dev", cut.Find(".version-info").TextContent));
    }
}

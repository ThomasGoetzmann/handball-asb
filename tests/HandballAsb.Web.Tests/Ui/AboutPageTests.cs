using System.Net;
using System.Text;
using Bunit;
using HandballAsb.Web.Auth;
using HandballAsb.Web.Pages;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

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

    [Fact]
    public void VerifierLesMisesAJour_SansNouvelleVersion_AfficheAJour()
    {
        // Arrange (issue #210)
        SignIn(hasMembership: true, Permissions.RenseignerPresence);
        AppUpdateModule.Setup<bool?>("checkForUpdate").SetResult(false);
        var cut = Render<About>();

        // Act
        cut.WaitForElement(".check-update").Click();

        // Assert
        cut.WaitForAssertion(() => Assert.Equal("Vous avez la dernière version.", cut.Find(".update-status").TextContent));
    }

    [Fact]
    public void VerifierLesMisesAJour_NouvelleVersionEnAttente_AfficheLaVersionDisponible()
    {
        // Arrange (issue #210)
        SignIn(hasMembership: true, Permissions.RenseignerPresence);
        Services.AddSingleton(new HttpClient(new BuildInfoHttpMessageHandler("""{"commit":"b2c3d4e","deployedAt":"21/10/2026 09:00"}"""))
        {
            BaseAddress = new Uri("http://localhost/"),
        });
        AppUpdateModule.Setup<bool?>("checkForUpdate").SetResult(true);
        var cut = Render<About>();

        // Act
        cut.WaitForElement(".check-update").Click();

        // Assert
        cut.WaitForAssertion(() => Assert.Equal(
            "Nouvelle version disponible : commit : b2c3d4e — 21/10/2026 09:00",
            cut.Find(".update-status").TextContent));
    }

    [Fact]
    public void MettreAJour_ActiveLaNouvelleVersion()
    {
        // Arrange (issue #210)
        SignIn(hasMembership: true, Permissions.RenseignerPresence);
        AppUpdateModule.Setup<bool?>("checkForUpdate").SetResult(true);
        var applyUpdate = AppUpdateModule.SetupVoid("applyUpdate");
        applyUpdate.SetVoidResult();
        var cut = Render<About>();
        cut.WaitForElement(".check-update").Click();

        // Act
        cut.WaitForElement(".apply-update").Click();

        // Assert
        cut.WaitForAssertion(() => Assert.Single(applyUpdate.Invocations));
    }

    [Fact]
    public void VerifierLesMisesAJour_SansServiceWorker_AfficheVerificationImpossible()
    {
        // Arrange (issue #210) : exécution locale, aucun service worker enregistré.
        SignIn(hasMembership: true, Permissions.RenseignerPresence);
        AppUpdateModule.Setup<bool?>("checkForUpdate").SetResult(null);
        var cut = Render<About>();

        // Act
        cut.WaitForElement(".check-update").Click();

        // Assert
        cut.WaitForAssertion(() => Assert.Equal("Vérification impossible pour le moment.", cut.Find(".update-status").TextContent));
    }

    [Fact]
    public void VerifierLesMisesAJour_HorsLigne_AfficheVerificationImpossible()
    {
        // Arrange (issue #210) : registration.update() échoue sans réseau.
        SignIn(hasMembership: true, Permissions.RenseignerPresence);
        AppUpdateModule.Setup<bool?>("checkForUpdate").SetException(new JSException("Failed to update a ServiceWorker"));
        var cut = Render<About>();

        // Act
        cut.WaitForElement(".check-update").Click();

        // Assert
        cut.WaitForAssertion(() => Assert.Equal("Vérification impossible pour le moment.", cut.Find(".update-status").TextContent));
    }

    /// <summary>Sert le build-info.json donné, 404 pour le reste (features.txt).</summary>
    private sealed class BuildInfoHttpMessageHandler(string json) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(request.RequestUri!.AbsolutePath == "/build-info.json"
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}

using HandballAsb.Web.Auth;
using HandballAsb.Web.Tests.EdgeFunctions;

namespace HandballAsb.Web.Tests.Auth;

public class LoginLinkClientTests
{
    [Fact]
    public async Task GenerateAsync_ReponsePasswordRequired_MarquePasswordRequired()
    {
        // Arrange
        var edgeFunctions = new InMemoryEdgeFunctions();
        edgeFunctions.Replies(true, false, new GenerateLoginLinkResponse { Error = "Mot de passe requis", PasswordRequired = true });
        var client = new LoginLinkClient(edgeFunctions);

        // Act
        var result = await client.GenerateAsync("admin", "https://app.test/");

        // Assert
        Assert.True(result.PasswordRequired);
    }

    [Fact]
    public async Task GenerateAsync_AvecMotDePasse_EnvoieLeMotDePasseALaFonctionLogin()
    {
        // Arrange
        var edgeFunctions = new InMemoryEdgeFunctions();
        edgeFunctions.Replies(true, true, new GenerateLoginLinkResponse { HashedToken = "jeton" });
        var client = new LoginLinkClient(edgeFunctions);

        // Act
        await client.GenerateAsync("admin", "https://app.test/", "secret-123");

        // Assert
        Assert.Multiple(
            () => Assert.Equal("login", edgeFunctions.LastName),
            () => Assert.Equal("""{"email":"admin","redirectTo":"https://app.test/","password":"secret-123"}""", edgeFunctions.LastPayloadJson));
    }

    [Fact]
    public async Task GenerateAsync_AppelleLaFonctionAvecLaCleAnonyme()
    {
        // Arrange
        var edgeFunctions = new InMemoryEdgeFunctions();
        var client = new LoginLinkClient(edgeFunctions);

        // Act
        await client.GenerateAsync("admin", "https://app.test/");

        // Assert
        Assert.Equal(HandballAsb.Web.EdgeFunctions.EdgeFunctionAuth.Anon, edgeFunctions.LastAuth);
    }

    [Fact]
    public async Task GenerateAsync_MotDePasseIncorrect_RelaieLeMessageDeLEdgeFunction()
    {
        // Arrange
        var edgeFunctions = new InMemoryEdgeFunctions();
        edgeFunctions.Replies(true, false, new GenerateLoginLinkResponse { Error = "Identifiant ou mot de passe incorrect" });
        var client = new LoginLinkClient(edgeFunctions);

        // Act
        var result = await client.GenerateAsync("admin", "https://app.test/", "mauvais");

        // Assert
        Assert.Equal("Identifiant ou mot de passe incorrect", result.Error);
    }

    [Fact]
    public async Task GenerateAsync_ReponseAvecJeton_RenvoieLeJetonSansErreur()
    {
        // Arrange
        var edgeFunctions = new InMemoryEdgeFunctions();
        edgeFunctions.Replies(true, true, new GenerateLoginLinkResponse { HashedToken = "jeton" });
        var client = new LoginLinkClient(edgeFunctions);

        // Act
        var result = await client.GenerateAsync("admin", "https://app.test/");

        // Assert
        Assert.Multiple(
            () => Assert.Equal("jeton", result.HashedToken),
            () => Assert.Null(result.Error));
    }

    [Fact]
    public async Task GenerateAsync_SuccesSansJeton_RenvoieUneErreur()
    {
        // Arrange
        var edgeFunctions = new InMemoryEdgeFunctions();
        edgeFunctions.Replies(true, true, new GenerateLoginLinkResponse());
        var client = new LoginLinkClient(edgeFunctions);

        // Act
        var result = await client.GenerateAsync("admin", "https://app.test/");

        // Assert
        Assert.Multiple(
            () => Assert.Null(result.HashedToken),
            () => Assert.False(string.IsNullOrEmpty(result.Error)));
    }

    [Fact]
    public async Task GenerateAsync_EchecHttpMemeAvecJeton_RenvoieUneErreur()
    {
        // Arrange
        var edgeFunctions = new InMemoryEdgeFunctions();
        edgeFunctions.Replies(true, false, new GenerateLoginLinkResponse { HashedToken = "jeton" });
        var client = new LoginLinkClient(edgeFunctions);

        // Act
        var result = await client.GenerateAsync("admin", "https://app.test/");

        // Assert
        Assert.Multiple(
            () => Assert.Null(result.HashedToken),
            () => Assert.False(string.IsNullOrEmpty(result.Error)));
    }

    [Fact]
    public async Task GenerateAsync_EmailInconnu_MarqueUnknownEmail()
    {
        // Arrange
        var edgeFunctions = new InMemoryEdgeFunctions();
        edgeFunctions.Replies(true, false, new GenerateLoginLinkResponse { Error = "Email inconnu", UnknownEmail = true });
        var client = new LoginLinkClient(edgeFunctions);

        // Act
        var result = await client.GenerateAsync("inconnu", "https://app.test/");

        // Assert
        Assert.True(result.UnknownEmail);
    }

    [Fact]
    public async Task GenerateAsync_FonctionInjoignable_RenvoieLeMessageParDefaut()
    {
        // Arrange
        var client = new LoginLinkClient(new InMemoryEdgeFunctions());

        // Act
        var result = await client.GenerateAsync("admin", "https://app.test/");

        // Assert
        Assert.Equal("Impossible de générer le lien. Réessaie dans un instant.", result.Error);
    }
}

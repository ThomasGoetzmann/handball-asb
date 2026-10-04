using System.Net;
using System.Text;
using HandballAsb.Web.Auth;
using Microsoft.Extensions.Configuration;

namespace HandballAsb.Web.Tests.Auth;

public class LoginLinkClientTests
{
    private static LoginLinkClient Create(StubHttpMessageHandler handler)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Supabase:Url"] = "https://example.test",
                ["Supabase:AnonKey"] = "anon-key",
            })
            .Build();
        return new LoginLinkClient(configuration, new HttpClient(handler));
    }

    [Fact]
    public async Task GenerateAsync_ReponsePasswordRequired_MarquePasswordRequired()
    {
        // Arrange
        var handler = new StubHttpMessageHandler(HttpStatusCode.BadRequest, """{"error":"Mot de passe requis","password_required":true}""");
        var client = Create(handler);

        // Act
        var result = await client.GenerateAsync("admin", "https://app.test/");

        // Assert
        Assert.True(result.PasswordRequired);
    }

    [Fact]
    public async Task GenerateAsync_AvecMotDePasse_EnvoieLeMotDePasseDansLeCorps()
    {
        // Arrange
        var handler = new StubHttpMessageHandler(HttpStatusCode.OK, """{"hashed_token":"jeton"}""");
        var client = Create(handler);

        // Act
        await client.GenerateAsync("admin", "https://app.test/", "secret-123");

        // Assert
        Assert.Contains("\"password\":\"secret-123\"", handler.RequestBody);
    }

    [Fact]
    public async Task GenerateAsync_MotDePasseIncorrect_RelaieLeMessageDeLEdgeFunction()
    {
        // Arrange
        var handler = new StubHttpMessageHandler(HttpStatusCode.Unauthorized, """{"error":"Identifiant ou mot de passe incorrect"}""");
        var client = Create(handler);

        // Act
        var result = await client.GenerateAsync("admin", "https://app.test/", "mauvais");

        // Assert
        Assert.Equal("Identifiant ou mot de passe incorrect", result.Error);
    }

    private sealed class StubHttpMessageHandler(HttpStatusCode status, string json) : HttpMessageHandler
    {
        public string? RequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }
    }
}

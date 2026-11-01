using System.Net;
using System.Net.Http.Json;
using System.Text;
using HandballAsb.Web.EdgeFunctions;
using Microsoft.Extensions.Configuration;

namespace HandballAsb.Web.Tests.EdgeFunctions;

public class HttpEdgeFunctionsTests
{
    private static HttpEdgeFunctions Create(StubHttpMessageHandler handler, string? accessToken = "user-jwt")
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Supabase:Url"] = "https://example.test",
                ["Supabase:AnonKey"] = "anon-key",
            })
            .Build();
        return new HttpEdgeFunctions(configuration, new HttpClient(handler), () => accessToken);
    }

    [Fact]
    public async Task AuthSession_EnvoieLeJwtDeLUtilisateurEnBearer()
    {
        // Arrange
        var handler = new StubHttpMessageHandler(HttpStatusCode.OK, "{}");
        var edgeFunctions = Create(handler);

        // Act
        await edgeFunctions.InvokeAsync<TestResponse>("ma-fonction", JsonContent.Create(new { a = 1 }));

        // Assert
        Assert.Multiple(
            () => Assert.Equal("anon-key", handler.ApiKeyHeader),
            () => Assert.Equal("Bearer user-jwt", handler.AuthorizationHeader));
    }

    [Fact]
    public async Task AuthAnon_EnvoieLaCleAnonymeEnApikeyEtEnBearer()
    {
        // Arrange
        var handler = new StubHttpMessageHandler(HttpStatusCode.OK, "{}");
        var edgeFunctions = Create(handler, accessToken: null);

        // Act
        await edgeFunctions.InvokeAsync<TestResponse>("ma-fonction", JsonContent.Create(new { a = 1 }), EdgeFunctionAuth.Anon);

        // Assert
        Assert.Multiple(
            () => Assert.Equal("anon-key", handler.ApiKeyHeader),
            () => Assert.Equal("Bearer anon-key", handler.AuthorizationHeader));
    }

    [Fact]
    public async Task AppelleLUrlDeLaFonction()
    {
        // Arrange
        var handler = new StubHttpMessageHandler(HttpStatusCode.OK, "{}");
        var edgeFunctions = Create(handler);

        // Act
        await edgeFunctions.InvokeAsync<TestResponse>("ma-fonction", null);

        // Assert
        Assert.Equal("https://example.test/functions/v1/ma-fonction", handler.RequestUri);
    }

    [Fact]
    public async Task EnvoieLePayloadEnJson()
    {
        // Arrange
        var handler = new StubHttpMessageHandler(HttpStatusCode.OK, "{}");
        var edgeFunctions = Create(handler);

        // Act
        await edgeFunctions.InvokeAsync<TestResponse>("ma-fonction", JsonContent.Create(new { matchId = 42 }));

        // Assert
        Assert.Equal("""{"matchId":42}""", handler.RequestBody);
    }

    [Fact]
    public async Task SansPayload_EnvoieUneRequeteSansCorps()
    {
        // Arrange
        var handler = new StubHttpMessageHandler(HttpStatusCode.OK, "{}");
        var edgeFunctions = Create(handler);

        // Act
        await edgeFunctions.InvokeAsync<TestResponse>("ma-fonction", null);

        // Assert
        Assert.Null(handler.RequestBody);
    }

    [Fact]
    public async Task SessionAbsente_NAppellePasLaFonction()
    {
        // Arrange
        var handler = new StubHttpMessageHandler(HttpStatusCode.OK, "{}");
        var edgeFunctions = Create(handler, accessToken: null);

        // Act
        var reply = await edgeFunctions.InvokeAsync<TestResponse>("ma-fonction", null);

        // Assert
        Assert.Multiple(
            () => Assert.False(reply.Reached),
            () => Assert.Equal(0, handler.CallCount));
    }

    [Fact]
    public async Task ReponseHttpOk_ExposeLeCorpsEtLeSucces()
    {
        // Arrange
        var handler = new StubHttpMessageHandler(HttpStatusCode.OK, """{"error":"avertissement"}""");
        var edgeFunctions = Create(handler);

        // Act
        var reply = await edgeFunctions.InvokeAsync<TestResponse>("ma-fonction", null);

        // Assert
        Assert.Multiple(
            () => Assert.True(reply.Reached),
            () => Assert.True(reply.HttpSucceeded),
            () => Assert.Equal("avertissement", reply.Body?.Error));
    }

    [Fact]
    public async Task ReponseHttpEnEchec_ExposeLeCorpsSansSucces()
    {
        // Arrange
        var handler = new StubHttpMessageHandler(HttpStatusCode.BadRequest, """{"error":"refusé"}""");
        var edgeFunctions = Create(handler);

        // Act
        var reply = await edgeFunctions.InvokeAsync<TestResponse>("ma-fonction", null);

        // Assert
        Assert.Multiple(
            () => Assert.True(reply.Reached),
            () => Assert.False(reply.HttpSucceeded),
            () => Assert.Equal("refusé", reply.Body?.Error));
    }

    [Fact]
    public async Task CorpsIllisible_JoignaitLaFonctionMaisSansCorps()
    {
        // Arrange
        var handler = new StubHttpMessageHandler(HttpStatusCode.OK, "pas du json");
        var edgeFunctions = Create(handler);

        // Act
        var reply = await edgeFunctions.InvokeAsync<TestResponse>("ma-fonction", null);

        // Assert
        Assert.Multiple(
            () => Assert.True(reply.Reached),
            () => Assert.Null(reply.Body));
    }

    [Fact]
    public async Task ErreurReseau_NeJoignaitPasLaFonction()
    {
        // Arrange
        var handler = new StubHttpMessageHandler(new HttpRequestException("réseau coupé"));
        var edgeFunctions = Create(handler);

        // Act
        var reply = await edgeFunctions.InvokeAsync<TestResponse>("ma-fonction", null);

        // Assert
        Assert.Multiple(
            () => Assert.False(reply.Reached),
            () => Assert.Null(reply.Body));
    }

    [Fact]
    public void ConfigurationSansUrl_Leve()
    {
        // Arrange
        var configuration = new ConfigurationBuilder().Build();

        // Act
        var act = () => new HttpEdgeFunctions(configuration, new HttpClient(), () => null);

        // Assert
        Assert.Throws<InvalidOperationException>(act);
    }

    [Fact]
    public void ErrorOr_SansCorps_RenvoieLeMessageParDefaut()
    {
        // Arrange
        var reply = new EdgeFunctionReply<TestResponse>(Reached: false, HttpSucceeded: false, Body: null);

        // Act
        var message = reply.ErrorOr("par défaut");

        // Assert
        Assert.Equal("par défaut", message);
    }

    [Fact]
    public void ErrorOr_AvecMessageDeLaFonction_RenvoieCeMessage()
    {
        // Arrange
        var reply = new EdgeFunctionReply<TestResponse>(true, false, new TestResponse { Error = "refusé" });

        // Act
        var message = reply.ErrorOr("par défaut");

        // Assert
        Assert.Equal("refusé", message);
    }

    private sealed class TestResponse : IEdgeFunctionResponse
    {
        [System.Text.Json.Serialization.JsonPropertyName("error")]
        public string? Error { get; set; }
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _status;
        private readonly string _json = string.Empty;
        private readonly Exception? _failure;

        public StubHttpMessageHandler(HttpStatusCode status, string json)
        {
            _status = status;
            _json = json;
        }

        public StubHttpMessageHandler(Exception failure) => _failure = failure;

        public int CallCount { get; private set; }

        public string? RequestUri { get; private set; }

        public string? RequestBody { get; private set; }

        public string? ApiKeyHeader { get; private set; }

        public string? AuthorizationHeader { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            if (_failure is not null)
            {
                throw _failure;
            }

            RequestUri = request.RequestUri?.ToString();
            RequestBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            ApiKeyHeader = request.Headers.GetValues("apikey").SingleOrDefault();
            AuthorizationHeader = request.Headers.Authorization?.ToString();
            return new HttpResponseMessage(_status) { Content = new StringContent(_json, Encoding.UTF8, "application/json") };
        }
    }
}

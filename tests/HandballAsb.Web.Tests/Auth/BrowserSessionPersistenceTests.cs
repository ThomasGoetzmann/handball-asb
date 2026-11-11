using Bunit;
using HandballAsb.Web.Auth;
using Microsoft.JSInterop;

namespace HandballAsb.Web.Tests.Auth;

/// <summary>
/// Relecture de la session stockée en localStorage, y compris celle écrite par une version
/// antérieure de l'app (SDK Supabase 1.x, sérialisée par Newtonsoft.Json).
/// </summary>
public sealed class BrowserSessionPersistenceTests : IDisposable
{
    private const string StorageKey = "handball-asb.supabase.session";

    // Forme écrite par le SDK 1.x : mêmes noms snake_case que l'API Gotrue.
    private const string SdkV1Session = """
        {"access_token":"jeton-acces","expires_in":3600,"provider_token":null,"provider_refresh_token":null,
         "refresh_token":"jeton-rafraichissement","token_type":"bearer",
         "user":{"id":"11111111-1111-1111-1111-111111111111","aud":"authenticated","role":"authenticated",
                 "email":"alice@example.com","app_metadata":{"provider":"email","providers":["email"]},
                 "user_metadata":{},"created_at":"2026-09-01T08:00:00Z"},
         "created_at":"2026-11-11T10:00:00.123Z"}
        """;

    private readonly BunitContext _context = new();

    private IJSInProcessRuntime JSRuntime => (IJSInProcessRuntime)_context.JSInterop.JSRuntime;

    public void Dispose() => _context.Dispose();

    [Fact]
    public void SessionEcriteParLeSdkV1_EstRelue()
    {
        // Arrange
        _context.JSInterop.Setup<string?>("localStorage.getItem", StorageKey).SetResult(SdkV1Session);
        var persistence = new BrowserSessionPersistence(JSRuntime);

        // Act
        var session = persistence.LoadSession();

        // Assert
        Assert.NotNull(session);
        Assert.Multiple(
            () => Assert.Equal("jeton-acces", session.AccessToken),
            () => Assert.Equal("jeton-rafraichissement", session.RefreshToken),
            () => Assert.Equal(3600, session.ExpiresIn),
            () => Assert.Equal("11111111-1111-1111-1111-111111111111", session.User?.Id),
            () => Assert.Equal("alice@example.com", session.User?.Email));
    }

    [Fact]
    public void SessionIllisible_AucuneSessionChargee()
    {
        // Arrange
        _context.JSInterop.Setup<string?>("localStorage.getItem", StorageKey).SetResult("{pas du json");
        var persistence = new BrowserSessionPersistence(JSRuntime);

        // Act
        var session = persistence.LoadSession();

        // Assert
        Assert.Null(session);
    }
}

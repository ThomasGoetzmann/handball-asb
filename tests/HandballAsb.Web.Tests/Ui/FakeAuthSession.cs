using HandballAsb.Web.Auth;

namespace HandballAsb.Web.Tests.Ui;

/// <summary>Double d'<see cref="IAuthSession"/> : l'état est fixé par le test, sans Gotrue.</summary>
internal sealed class FakeAuthSession : IAuthSession
{
    public AuthSessionState Current { get; set; } = new AuthSessionState.Loading();

    public event Action<AuthSessionState>? Changed;

    public bool SignedOut { get; private set; }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task SignOutAsync()
    {
        SignedOut = true;
        return Task.CompletedTask;
    }

    public Task SignInWithTokenHashAsync(string tokenHash) => Task.CompletedTask;

    public void NotifyDisplayNameChanged(string displayName)
    {
        if (Current is AuthSessionState.Authenticated authenticated)
        {
            Current = authenticated with { DisplayName = displayName };
            Changed?.Invoke(Current);
        }
    }
}

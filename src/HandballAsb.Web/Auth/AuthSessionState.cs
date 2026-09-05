namespace HandballAsb.Web.Auth;

/// <summary>
/// État de la session, exposé par <see cref="AuthSession"/> :
/// tout ce dont un appelant (page, futur composant) a besoin, sans toucher au <c>Session</c> du SDK Gotrue.
/// </summary>
public abstract record AuthSessionState
{
    public sealed record Loading : AuthSessionState;

    public sealed record Anonymous : AuthSessionState;

    public sealed record Authenticated(Guid UserId, string Email, string? DisplayName, bool IsAdmin) : AuthSessionState;
}

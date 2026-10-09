namespace HandballAsb.Web.Auth;

/// <summary>
/// Seam de la session courante : <see cref="AuthSession"/> (Supabase) en prod,
/// un double en test de composant (bUnit), qui n'a ni Gotrue ni navigateur.
/// </summary>
public interface IAuthSession
{
    AuthSessionState Current { get; }

    /// <summary>
    /// Notifie chaque nouvel état — à charge de l'appelant de se replanifier sur son thread de rendu
    /// (ex. <c>InvokeAsync(StateHasChanged)</c> côté Blazor).
    /// </summary>
    event Action<AuthSessionState>? Changed;

    /// <summary>Amorce la session, sans effet si déjà appelée.</summary>
    Task InitializeAsync();

    Task SignOutAsync();

    Task SignInWithTokenHashAsync(string tokenHash);

    void NotifyDisplayNameChanged(string displayName);
}

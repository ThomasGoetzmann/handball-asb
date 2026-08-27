using Supabase.Gotrue;
using Supabase.Gotrue.Interfaces;

namespace HandballAsb.Web.Auth;

/// <summary>
/// Session Supabase courante (spec §5.2), sous une seule interface :
/// amorçage (session persistée + lien magique), écoute des changements, déconnexion.
/// Cache l'ordre imposé par le SDK Gotrue (voir <see cref="InitializeAsync"/>), la lecture/le nettoyage
/// de l'URL du lien magique, et la réclamation d'Invitation (<see cref="SessionClaimService"/>).
/// </summary>
public sealed class AuthSession : IDisposable
{
    private readonly Supabase.Client _client;
    private readonly BrowserInterop _browserInterop;
    private readonly SessionClaimService _claimService;
    private IGotrueClient<User, Session>.AuthEventHandler? _authListener;
    private bool _initialized;

    public AuthSession(Supabase.Client client, BrowserInterop browserInterop, SessionClaimService claimService)
    {
        _client = client;
        _browserInterop = browserInterop;
        _claimService = claimService;
    }

    public AuthSessionState Current { get; private set; } = new AuthSessionState.Loading();

    /// <summary>
    /// Notifie chaque nouvel état — à charge de l'appelant de se replanifier sur son thread de rendu
    /// (ex. <c>InvokeAsync(StateHasChanged)</c> côté Blazor).
    /// </summary>
    public event Action<AuthSessionState>? Changed;

    /// <summary>
    /// Amorce la session. Sans effet si déjà appelée (une page qu'on revisite ne réamorce pas) :
    /// l'appelant peut donc l'appeler sans savoir si c'est la première fois.
    /// </summary>
    public async Task InitializeAsync()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;

        // Recharge la session persistée (localStorage), puis la rafraîchit.
        // Les deux appels sont nécessaires : InitializeAsync() seul appelle RetrieveSessionAsync(),
        // qui ne fait rien tant qu'aucune CurrentSession n'existe déjà en mémoire.
        // LoadSession() (synchrone, via BrowserSessionPersistence) doit donc s'exécuter en premier,
        // pour peupler cette session avant que InitializeAsync() puisse la rafraîchir.
        _client.Auth.LoadSession();
        await _client.InitializeAsync();

        // Réception du lien magique (spec §5.2) :
        // les tokens arrivent dans le fragment d'URL (#access_token=...), jamais vus côté serveur.
        // Le SDK sait les extraire lui-même depuis l'URL courante.
        var currentUrl = await _browserInterop.GetCurrentUrlAsync();
        if (currentUrl.Contains("access_token=", StringComparison.Ordinal))
        {
            await _client.Auth.GetSessionFromUrl(new Uri(currentUrl));
            await _browserInterop.ClearUrlFragmentAsync();
        }

        // Réagit aux changements ultérieurs (déconnexion, rafraîchissement de token),
        // sans recharger la page.
        _authListener = (_, _) => _ = RefreshAsync();
        _client.Auth.AddStateChangedListener(_authListener);

        await RefreshAsync();
    }

    public Task SignOutAsync() => _client.Auth.SignOut();

    /// <summary>
    /// Établit la session à partir du <c>hashed_token</c> renvoyé par l'Edge Function
    /// <c>generate-login-link</c> (reconnexion self-service, issue #53) — contrairement à
    /// l'Invitation, aucune redirection par URL n'est impliquée ici.
    /// </summary>
    public async Task SignInWithTokenHashAsync(string tokenHash)
    {
        await _client.Auth.VerifyTokenHash(tokenHash, Constants.EmailOtpType.MagicLink);
        await RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        Current = await ResolveStateAsync();
        Changed?.Invoke(Current);
    }

    private async Task<AuthSessionState> ResolveStateAsync()
    {
        var session = _client.Auth.CurrentSession;
        if (session?.User?.Id is not { } userId || session.User?.Email is not { } email)
        {
            return new AuthSessionState.Anonymous();
        }

        // Exécuté à chaque connexion, pas seulement la première (spec §5.2).
        var displayName = await _claimService.ClaimAsync(session);

        return new AuthSessionState.Authenticated(Guid.Parse(userId), email, displayName);
    }

    public void Dispose()
    {
        if (_authListener is not null)
        {
            _client.Auth.RemoveStateChangedListener(_authListener);
        }
    }
}

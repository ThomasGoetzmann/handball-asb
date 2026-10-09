using Microsoft.AspNetCore.Components;

namespace HandballAsb.Web.Auth;

/// <summary>
/// Base des pages accessibles uniquement aux utilisateurs connectés (spec #74) :
/// amorce la session, réagit à ses changements, et redirige vers <c>/login</c>
/// (avec le chemin visé en <c>returnUrl</c>) dès que l'état résolu est anonyme —
/// qu'il le soit dès le chargement (lien profond) ou suite à une déconnexion.
/// Les pages dérivées implémentent <see cref="OnAuthenticatedAsync"/> à la place de
/// <c>OnInitializedAsync</c>, appelé une seule fois dès que la session est authentifiée.
/// </summary>
public abstract class AuthenticatedPageBase : ComponentBase, IDisposable
{
    [Inject]
    protected IAuthSession AuthSession { get; set; } = default!;

    [Inject]
    protected NavigationManager NavigationManager { get; set; } = default!;

    private bool _authenticatedHandled;

    /// <summary>
    /// L'utilisateur authentifié, une fois la session résolue — <c>null</c> tant qu'elle charge
    /// (l'utilisateur anonyme, lui, ne voit jamais cette page : il est redirigé avant).
    /// </summary>
    protected AuthSessionState.Authenticated? Authenticated => AuthSession.Current as AuthSessionState.Authenticated;

    protected sealed override async Task OnInitializedAsync()
    {
        AuthSession.Changed += OnAuthSessionChanged;
        await AuthSession.InitializeAsync();
        await HandleStateAsync(AuthSession.Current);
    }

    /// <summary>
    /// Appelé une seule fois, dès que la session est authentifiée pour la première fois sur cette page.
    /// </summary>
    protected virtual Task OnAuthenticatedAsync(AuthSessionState.Authenticated authenticated) => Task.CompletedTask;

    private void OnAuthSessionChanged(AuthSessionState state) => _ = InvokeAsync(() => HandleStateAsync(state));

    private async Task HandleStateAsync(AuthSessionState state)
    {
        if (state is AuthSessionState.Anonymous)
        {
            LoginRedirect.ToLogin(NavigationManager);
            return;
        }

        if (state is AuthSessionState.Authenticated authenticated && !_authenticatedHandled)
        {
            _authenticatedHandled = true;
            await OnAuthenticatedAsync(authenticated);
        }

        StateHasChanged();
    }

    public virtual void Dispose() => AuthSession.Changed -= OnAuthSessionChanged;
}

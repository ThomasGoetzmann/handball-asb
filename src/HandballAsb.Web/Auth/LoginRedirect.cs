using Microsoft.AspNetCore.Components;

namespace HandballAsb.Web.Auth;

/// <summary>
/// Redirection vers <c>/login</c> pour un utilisateur anonyme, avec le chemin visé en
/// <c>returnUrl</c> (spec #74 : deep link non authentifié). Partagée entre <see cref="AuthenticatedPageBase"/>
/// et <c>AppLayout</c>, qui peuvent l'un comme l'autre être le premier à constater l'état anonyme.
/// </summary>
public static class LoginRedirect
{
    public static void ToLogin(NavigationManager navigationManager)
    {
        var returnUrl = Uri.EscapeDataString(new Uri(navigationManager.Uri).PathAndQuery);
        navigationManager.NavigateTo($"/login?returnUrl={returnUrl}", replace: true);
    }
}

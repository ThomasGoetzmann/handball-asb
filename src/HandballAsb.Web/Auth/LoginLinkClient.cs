using System.Net.Http.Json;
using HandballAsb.Web.EdgeFunctions;

namespace HandballAsb.Web.Auth;

/// <summary>
/// Client de l'Edge Function <c>login</c> (supabase/functions/login) :
/// génère un lien de connexion, sans envoi d'email — voir l'appelant (<c>Components/LoginForm.razor</c>)
/// pour le compromis de sécurité v1 assumé.
/// </summary>
public sealed class LoginLinkClient(IEdgeFunctions edgeFunctions)
{
    private const string DefaultErrorMessage = "Impossible de générer le lien. Réessaie dans un instant.";

    public async Task<GenerateLoginLinkResponse> GenerateAsync(string email, string redirectTo, string? password = null)
    {
        var reply = await edgeFunctions.InvokeAsync<GenerateLoginLinkResponse>(
            "login", JsonContent.Create(new { email, redirectTo, password }), EdgeFunctionAuth.Anon);

        return reply.SuccessBody(body => body.HashedToken is not null)
            ?? new GenerateLoginLinkResponse
            {
                Error = reply.ErrorOr(DefaultErrorMessage),
                UnknownEmail = reply.Body?.UnknownEmail ?? false,
                PasswordRequired = reply.Body?.PasswordRequired ?? false,
            };
    }
}

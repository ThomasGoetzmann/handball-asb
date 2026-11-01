using System.Text.Json.Serialization;
using HandballAsb.Web.EdgeFunctions;

namespace HandballAsb.Web.Auth;

/// <summary>
/// Réponse de l'Edge Function <c>login</c> (supabase/functions/login).
/// </summary>
public sealed class GenerateLoginLinkResponse : IEdgeFunctionResponse
{
    [JsonPropertyName("hashed_token")]
    public string? HashedToken { get; set; }

    [JsonPropertyName("error")]
    public string? Error { get; set; }

    /// <summary>
    /// Distingue un email inconnu de Supabase Auth (l'appelant doit demander la création de son compte)
    /// d'un échec technique de génération — voir supabase/functions/login/index.ts.
    /// </summary>
    [JsonPropertyName("unknown_email")]
    public bool UnknownEmail { get; set; }

    /// <summary>
    /// Le compte a un mot de passe : l'email seul est refusé, le formulaire doit demander le mot de passe
    /// (voir docs/adr/0002-mot-de-passe-facultatif-par-utilisateur.md).
    /// </summary>
    [JsonPropertyName("password_required")]
    public bool PasswordRequired { get; set; }
}

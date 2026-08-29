using System.Text.Json.Serialization;

namespace HandballAsb.Web.Auth;

/// <summary>
/// Réponse de l'Edge Function <c>generate-login-link</c> (supabase/functions/generate-login-link).
/// </summary>
public sealed class GenerateLoginLinkResponse
{
    [JsonPropertyName("hashed_token")]
    public string? HashedToken { get; set; }

    [JsonPropertyName("error")]
    public string? Error { get; set; }

    /// <summary>
    /// Distingue un email inconnu de Supabase Auth (l'appelant doit demander la création de son compte)
    /// d'un échec technique de génération — voir supabase/functions/generate-login-link/index.ts.
    /// </summary>
    [JsonPropertyName("unknown_email")]
    public bool UnknownEmail { get; set; }
}

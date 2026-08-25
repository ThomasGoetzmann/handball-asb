using System.Text.Json.Serialization;

namespace HandballAsb.Web.Auth;

/// <summary>
/// Réponse de l'Edge Function <c>generate-login-link</c> (supabase/functions/generate-login-link).
/// </summary>
public sealed class GenerateLoginLinkResponse
{
    [JsonPropertyName("action_link")]
    public string? ActionLink { get; set; }

    [JsonPropertyName("error")]
    public string? Error { get; set; }
}

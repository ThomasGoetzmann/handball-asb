using System.Text.Json.Serialization;

namespace HandballAsb.Web.Invitations;

/// <summary>
/// Réponse de l'Edge Function <c>generate-invitation-link</c> (supabase/functions/generate-invitation-link).
/// </summary>
public sealed class GenerateInvitationLinkResponse
{
    [JsonPropertyName("action_link")]
    public string? ActionLink { get; set; }

    [JsonPropertyName("error")]
    public string? Error { get; set; }
}

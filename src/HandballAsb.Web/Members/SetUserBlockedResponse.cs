using System.Text.Json.Serialization;

namespace HandballAsb.Web.Members;

/// <summary>Réponse de l'Edge Function <c>set-user-blocked</c> (supabase/functions/set-user-blocked).</summary>
public sealed class SetUserBlockedResponse
{
    [JsonPropertyName("ok")]
    public bool Ok { get; set; }

    [JsonPropertyName("error")]
    public string? Error { get; set; }
}

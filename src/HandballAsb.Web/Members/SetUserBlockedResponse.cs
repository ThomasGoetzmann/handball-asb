using System.Text.Json.Serialization;
using HandballAsb.Web.EdgeFunctions;

namespace HandballAsb.Web.Members;

/// <summary>Réponse de l'Edge Function <c>set-user-blocked</c> (supabase/functions/set-user-blocked).</summary>
public sealed class SetUserBlockedResponse : IEdgeFunctionResponse
{
    [JsonPropertyName("ok")]
    public bool Ok { get; set; }

    [JsonPropertyName("error")]
    public string? Error { get; set; }
}

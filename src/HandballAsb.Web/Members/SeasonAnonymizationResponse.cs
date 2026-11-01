using System.Text.Json.Serialization;
using HandballAsb.Web.EdgeFunctions;

namespace HandballAsb.Web.Members;

/// <summary>Réponse de l'Edge Function <c>season-anonymization</c> (supabase/functions/season-anonymization).</summary>
public sealed class SeasonAnonymizationResponse : IEdgeFunctionResponse
{
    [JsonPropertyName("ok")]
    public bool Ok { get; set; }

    [JsonPropertyName("anonymizedCount")]
    public int AnonymizedCount { get; set; }

    [JsonPropertyName("error")]
    public string? Error { get; set; }
}

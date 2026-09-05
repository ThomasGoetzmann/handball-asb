using System.Text.Json.Serialization;

namespace HandballAsb.Web.Members;

/// <summary>Réponse de l'Edge Function <c>season-anonymization</c> (supabase/functions/season-anonymization).</summary>
public sealed class SeasonAnonymizationResponse
{
    [JsonPropertyName("ok")]
    public bool Ok { get; set; }

    [JsonPropertyName("anonymizedCount")]
    public int AnonymizedCount { get; set; }

    [JsonPropertyName("error")]
    public string? Error { get; set; }
}

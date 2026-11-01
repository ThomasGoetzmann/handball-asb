using System.Text.Json.Serialization;
using HandballAsb.Web.EdgeFunctions;

namespace HandballAsb.Web.Administration;

/// <summary>Réponse de l'Edge Function <c>trigger-ffhb-scraper</c> (supabase/functions/trigger-ffhb-scraper).</summary>
public sealed class TriggerScraperResponse : IEdgeFunctionResponse
{
    [JsonPropertyName("ok")]
    public bool Ok { get; set; }

    [JsonPropertyName("error")]
    public string? Error { get; set; }
}

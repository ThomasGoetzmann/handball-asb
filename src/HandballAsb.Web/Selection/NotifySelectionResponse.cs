using System.Text.Json.Serialization;
using HandballAsb.Web.EdgeFunctions;

namespace HandballAsb.Web.Selection;

/// <summary>Réponse de l'Edge Function <c>notify-selection</c> (supabase/functions/notify-selection).</summary>
public sealed class NotifySelectionResponse : IEdgeFunctionResponse
{
    [JsonPropertyName("notifiedCount")]
    public int? NotifiedCount { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }

    [JsonPropertyName("error")]
    public string? Error { get; set; }
}

using System.Text.Json.Serialization;
using HandballAsb.Web.EdgeFunctions;

namespace HandballAsb.Web.Members;

/// <summary>Réponse de l'Edge Function <c>create-user</c> (supabase/functions/create-user).</summary>
public sealed class CreateUserResponse : IEdgeFunctionResponse
{
    [JsonPropertyName("id")]
    public Guid? Id { get; set; }

    [JsonPropertyName("error")]
    public string? Error { get; set; }
}

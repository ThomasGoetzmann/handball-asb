using System.Text.Json.Serialization;

namespace HandballAsb.Web.Members;

/// <summary>Réponse de l'Edge Function <c>create-user</c> (supabase/functions/create-user).</summary>
public sealed class CreateUserResponse
{
    [JsonPropertyName("id")]
    public Guid? Id { get; set; }

    [JsonPropertyName("error")]
    public string? Error { get; set; }
}

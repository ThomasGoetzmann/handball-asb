using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;

namespace HandballAsb.Web.Members;

/// <summary>
/// Client de l'Edge Function <c>create-user</c> (supabase/functions/create-user, issue #75) :
/// appelée avec le JWT de l'Entraîneur/Admin déjà connecté — c'est cette identité qui prouve son
/// autorisation côté Function, pas de logique de rôle dupliquée ici.
/// </summary>
public sealed class CreateUserClient
{
    private const string DefaultErrorMessage = "Impossible de créer l'Utilisateur. Réessaie dans un instant.";

    private readonly HttpClient _httpClient = new();
    private readonly Supabase.Client _client;
    private readonly string _supabaseUrl;
    private readonly string _anonKey;

    public CreateUserClient(Supabase.Client client, IConfiguration configuration)
    {
        _client = client;
        _supabaseUrl = configuration["Supabase:Url"]
            ?? throw new InvalidOperationException("Configuration manquante : Supabase:Url (wwwroot/appsettings.json).");
        _anonKey = configuration["Supabase:AnonKey"]
            ?? throw new InvalidOperationException("Configuration manquante : Supabase:AnonKey (wwwroot/appsettings.json).");
    }

    public async Task<CreateUserResponse> CreateAsync(string email, string displayName)
    {
        var accessToken = _client.Auth.CurrentSession?.AccessToken;
        if (accessToken is null)
        {
            return new CreateUserResponse { Error = DefaultErrorMessage };
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{_supabaseUrl}/functions/v1/create-user")
            {
                Content = JsonContent.Create(new { email, displayName }),
            };
            request.Headers.Add("apikey", _anonKey);
            request.Headers.Add("Authorization", $"Bearer {accessToken}");

            var response = await _httpClient.SendAsync(request);
            var body = await response.Content.ReadFromJsonAsync<CreateUserResponse>();

            if (!response.IsSuccessStatusCode || body?.Id is null)
            {
                return new CreateUserResponse { Error = body?.Error ?? DefaultErrorMessage };
            }

            return body;
        }
        catch (Exception)
        {
            return new CreateUserResponse { Error = DefaultErrorMessage };
        }
    }
}

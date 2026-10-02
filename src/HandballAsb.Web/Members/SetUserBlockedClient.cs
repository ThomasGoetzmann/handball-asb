using HandballAsb.Web.Caching;
using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;

namespace HandballAsb.Web.Members;

/// <summary>
/// Client de l'Edge Function <c>set-user-blocked</c> (supabase/functions/set-user-blocked, issue #75) :
/// appelée avec le JWT de l'Admin déjà connecté — c'est cette identité qui prouve son autorisation
/// côté Function, pas de logique de rôle dupliquée ici.
/// </summary>
public sealed class SetUserBlockedClient
{
    private const string DefaultErrorMessage = "Impossible de modifier le Blocage. Réessaie dans un instant.";

    private readonly HttpClient _httpClient = new();
    private readonly Supabase.Client _client;
    private readonly ReferenceDataService _referenceData;
    private readonly string _supabaseUrl;
    private readonly string _anonKey;

    public SetUserBlockedClient(Supabase.Client client, ReferenceDataService referenceData, IConfiguration configuration)
    {
        _client = client;
        _referenceData = referenceData;
        _supabaseUrl = configuration["Supabase:Url"]
            ?? throw new InvalidOperationException("Configuration manquante : Supabase:Url (wwwroot/appsettings.json).");
        _anonKey = configuration["Supabase:AnonKey"]
            ?? throw new InvalidOperationException("Configuration manquante : Supabase:AnonKey (wwwroot/appsettings.json).");
    }

    public async Task<SetUserBlockedResponse> SetBlockedAsync(Guid userId, bool blocked)
    {
        var accessToken = _client.Auth.CurrentSession?.AccessToken;
        if (accessToken is null)
        {
            return new SetUserBlockedResponse { Error = DefaultErrorMessage };
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{_supabaseUrl}/functions/v1/set-user-blocked")
            {
                Content = JsonContent.Create(new { userId, blocked }),
            };
            request.Headers.Add("apikey", _anonKey);
            request.Headers.Add("Authorization", $"Bearer {accessToken}");

            var response = await _httpClient.SendAsync(request);
            _referenceData.Invalidate();
            var body = await response.Content.ReadFromJsonAsync<SetUserBlockedResponse>();

            if (!response.IsSuccessStatusCode || body?.Ok != true)
            {
                return new SetUserBlockedResponse { Error = body?.Error ?? DefaultErrorMessage };
            }

            return body;
        }
        catch (Exception)
        {
            return new SetUserBlockedResponse { Error = DefaultErrorMessage };
        }
    }
}

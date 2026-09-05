using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;

namespace HandballAsb.Web.Administration;

/// <summary>
/// Client de l'Edge Function <c>trigger-ffhb-scraper</c> (supabase/functions/trigger-ffhb-scraper,
/// issue #120) : appelée avec le JWT de l'Admin déjà connecté — c'est cette identité qui prouve
/// son autorisation côté Function, pas de logique de rôle dupliquée ici.
/// </summary>
public sealed class TriggerScraperClient
{
    private const string DefaultErrorMessage = "Impossible de relancer l'import FFHB. Réessaie dans un instant.";

    private readonly HttpClient _httpClient = new();
    private readonly Supabase.Client _client;
    private readonly string _supabaseUrl;
    private readonly string _anonKey;

    public TriggerScraperClient(Supabase.Client client, IConfiguration configuration)
    {
        _client = client;
        _supabaseUrl = configuration["Supabase:Url"]
            ?? throw new InvalidOperationException("Configuration manquante : Supabase:Url (wwwroot/appsettings.json).");
        _anonKey = configuration["Supabase:AnonKey"]
            ?? throw new InvalidOperationException("Configuration manquante : Supabase:AnonKey (wwwroot/appsettings.json).");
    }

    public async Task<TriggerScraperResponse> TriggerAsync()
    {
        var accessToken = _client.Auth.CurrentSession?.AccessToken;
        if (accessToken is null)
        {
            return new TriggerScraperResponse { Error = DefaultErrorMessage };
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{_supabaseUrl}/functions/v1/trigger-ffhb-scraper");
            request.Headers.Add("apikey", _anonKey);
            request.Headers.Add("Authorization", $"Bearer {accessToken}");

            var response = await _httpClient.SendAsync(request);
            var body = await response.Content.ReadFromJsonAsync<TriggerScraperResponse>();

            if (!response.IsSuccessStatusCode || body?.Ok != true)
            {
                return new TriggerScraperResponse { Error = body?.Error ?? DefaultErrorMessage };
            }

            return body;
        }
        catch (Exception)
        {
            return new TriggerScraperResponse { Error = DefaultErrorMessage };
        }
    }
}

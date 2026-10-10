using System.Net.Http.Json;

namespace HandballAsb.Web.Selection;

/// <summary>
/// Client de l'Edge Function <c>notify-selection</c> (supabase/functions/notify-selection, issue
/// #203) : appelée avec le JWT de l'Entraîneur déjà connecté — c'est cette identité qui prouve son
/// autorisation côté Function, pas de logique de rôle dupliquée ici.
/// </summary>
public sealed class NotifySelectionClient
{
    private const string DefaultErrorMessage = "Impossible de notifier les joueurs. Réessaie dans un instant.";

    private readonly HttpClient _httpClient = new();
    private readonly Supabase.Client _client;
    private readonly string _supabaseUrl;
    private readonly string _anonKey;

    public NotifySelectionClient(Supabase.Client client, IConfiguration configuration)
    {
        _client = client;
        _supabaseUrl = configuration["Supabase:Url"]
            ?? throw new InvalidOperationException("Configuration manquante : Supabase:Url (wwwroot/appsettings.json).");
        _anonKey = configuration["Supabase:AnonKey"]
            ?? throw new InvalidOperationException("Configuration manquante : Supabase:AnonKey (wwwroot/appsettings.json).");
    }

    public async Task<NotifySelectionResponse> NotifyAsync(Guid matchId)
    {
        var accessToken = _client.Auth.CurrentSession?.AccessToken;
        if (accessToken is null)
        {
            return new NotifySelectionResponse { Error = DefaultErrorMessage };
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{_supabaseUrl}/functions/v1/notify-selection")
            {
                Content = JsonContent.Create(new { matchId }),
            };
            request.Headers.Add("apikey", _anonKey);
            request.Headers.Add("Authorization", $"Bearer {accessToken}");

            var response = await _httpClient.SendAsync(request);
            var body = await response.Content.ReadFromJsonAsync<NotifySelectionResponse>();

            if (!response.IsSuccessStatusCode || body?.Message is null)
            {
                return new NotifySelectionResponse { Error = body?.Error ?? DefaultErrorMessage };
            }

            return body;
        }
        catch (Exception)
        {
            return new NotifySelectionResponse { Error = DefaultErrorMessage };
        }
    }
}

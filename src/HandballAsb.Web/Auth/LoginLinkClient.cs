using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;

namespace HandballAsb.Web.Auth;

/// <summary>
/// Client de l'Edge Function <c>generate-login-link</c> (supabase/functions/generate-login-link) :
/// génère un lien de connexion, sans envoi d'email — voir l'appelant (<c>Components/LoginForm.razor</c>)
/// pour le compromis de sécurité v1 assumé.
/// </summary>
public sealed class LoginLinkClient
{
    private const string DefaultErrorMessage = "Impossible de générer le lien. Réessaie dans un instant.";

    private readonly HttpClient _httpClient = new();
    private readonly string _supabaseUrl;
    private readonly string _anonKey;

    public LoginLinkClient(IConfiguration configuration)
    {
        _supabaseUrl = configuration["Supabase:Url"]
            ?? throw new InvalidOperationException("Configuration manquante : Supabase:Url (wwwroot/appsettings.json).");
        _anonKey = configuration["Supabase:AnonKey"]
            ?? throw new InvalidOperationException("Configuration manquante : Supabase:AnonKey (wwwroot/appsettings.json).");
    }

    public async Task<GenerateLoginLinkResponse> GenerateAsync(string email, string redirectTo)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{_supabaseUrl}/functions/v1/generate-login-link")
            {
                Content = JsonContent.Create(new { email, redirectTo }),
            };
            request.Headers.Add("apikey", _anonKey);
            request.Headers.Add("Authorization", $"Bearer {_anonKey}");

            var response = await _httpClient.SendAsync(request);
            var body = await response.Content.ReadFromJsonAsync<GenerateLoginLinkResponse>();

            if (!response.IsSuccessStatusCode || body?.HashedToken is null)
            {
                return new GenerateLoginLinkResponse
                {
                    Error = body?.Error ?? DefaultErrorMessage,
                    UnknownEmail = body?.UnknownEmail ?? false,
                };
            }

            return body;
        }
        catch (Exception)
        {
            return new GenerateLoginLinkResponse { Error = DefaultErrorMessage };
        }
    }
}

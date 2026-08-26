using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;

namespace HandballAsb.Web.Invitations;

/// <summary>
/// Client de l'Edge Function <c>generate-invitation-link</c> (supabase/functions/generate-invitation-link,
/// spec §5.1 étapes 2-3) : contrairement à <see cref="Auth.LoginLinkClient"/>, appelée avec le JWT de
/// l'Entraîneur/Admin déjà connecté — c'est cette ligne qui prouve son autorisation côté Function (RLS),
/// pas de logique de rôle dupliquée ici.
/// </summary>
public sealed class InvitationLinkClient
{
    private const string DefaultErrorMessage = "Impossible de générer le lien. Réessaie dans un instant.";

    private readonly HttpClient _httpClient = new();
    private readonly Supabase.Client _client;
    private readonly string _supabaseUrl;
    private readonly string _anonKey;

    public InvitationLinkClient(Supabase.Client client, IConfiguration configuration)
    {
        _client = client;
        _supabaseUrl = configuration["Supabase:Url"]
            ?? throw new InvalidOperationException("Configuration manquante : Supabase:Url (wwwroot/appsettings.json).");
        _anonKey = configuration["Supabase:AnonKey"]
            ?? throw new InvalidOperationException("Configuration manquante : Supabase:AnonKey (wwwroot/appsettings.json).");
    }

    /// <param name="redirectTo">
    /// Origine de l'app à rouvrir une fois le lien vérifié (voir <see cref="Auth.LoginLinkClient"/>) —
    /// sans elle, Supabase Auth retombe sur le "Site URL" par défaut du projet, qui ne correspond
    /// pas forcément à l'app réellement déployée.
    /// </param>
    public async Task<GenerateInvitationLinkResponse> GenerateAsync(Guid invitationId, string redirectTo)
    {
        var accessToken = _client.Auth.CurrentSession?.AccessToken;
        if (accessToken is null)
        {
            return new GenerateInvitationLinkResponse { Error = DefaultErrorMessage };
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{_supabaseUrl}/functions/v1/generate-invitation-link")
            {
                Content = JsonContent.Create(new { invitationId, redirectTo }),
            };
            request.Headers.Add("apikey", _anonKey);
            request.Headers.Add("Authorization", $"Bearer {accessToken}");

            var response = await _httpClient.SendAsync(request);
            var body = await response.Content.ReadFromJsonAsync<GenerateInvitationLinkResponse>();

            if (!response.IsSuccessStatusCode || body?.ActionLink is null)
            {
                return new GenerateInvitationLinkResponse { Error = body?.Error ?? DefaultErrorMessage };
            }

            return body;
        }
        catch (Exception)
        {
            return new GenerateInvitationLinkResponse { Error = DefaultErrorMessage };
        }
    }
}

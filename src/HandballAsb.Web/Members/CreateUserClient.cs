using HandballAsb.Web.Caching;
using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;

namespace HandballAsb.Web.Members;

/// <summary>
/// Client de l'Edge Function <c>create-user</c> (supabase/functions/create-user, issue #75) :
/// appelée avec le JWT de l'Admin/Responsable déjà connecté — c'est cette identité qui prouve son
/// autorisation côté Function, pas de logique de rôle dupliquée ici.
///
/// Réécriture atomique (issue #181, parcours Inscrire) : Adhésions Joueur/Entraîneur
/// (playerTeamIds/coachTeamIds) et Rôles globaux Bénévole/Responsable (globalRoles) créés dans le
/// même appel que l'identité — jamais en plusieurs étapes séparées.
/// </summary>
public sealed class CreateUserClient
{
    private const string DefaultErrorMessage = "Impossible de créer l'Utilisateur. Réessaie dans un instant.";

    private readonly HttpClient _httpClient = new();
    private readonly Supabase.Client _client;
    private readonly ReferenceDataService _referenceData;
    private readonly string _supabaseUrl;
    private readonly string _anonKey;

    public CreateUserClient(Supabase.Client client, ReferenceDataService referenceData, IConfiguration configuration)
    {
        _client = client;
        _referenceData = referenceData;
        _supabaseUrl = configuration["Supabase:Url"]
            ?? throw new InvalidOperationException("Configuration manquante : Supabase:Url (wwwroot/appsettings.json).");
        _anonKey = configuration["Supabase:AnonKey"]
            ?? throw new InvalidOperationException("Configuration manquante : Supabase:AnonKey (wwwroot/appsettings.json).");
    }

    public async Task<CreateUserResponse> CreateAsync(
        string email,
        string displayName,
        IReadOnlyList<Guid> playerTeamIds,
        IReadOnlyList<Guid> coachTeamIds,
        IReadOnlyList<string> globalRoles)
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
                Content = JsonContent.Create(new { email, displayName, playerTeamIds, coachTeamIds, globalRoles }),
            };
            request.Headers.Add("apikey", _anonKey);
            request.Headers.Add("Authorization", $"Bearer {accessToken}");

            var response = await _httpClient.SendAsync(request);
            _referenceData.Invalidate();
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

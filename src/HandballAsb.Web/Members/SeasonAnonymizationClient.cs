using System.Net.Http.Json;
using HandballAsb.Web.EdgeFunctions;

namespace HandballAsb.Web.Members;

/// <summary>
/// Client de l'Edge Function <c>season-anonymization</c> (supabase/functions/season-anonymization,
/// issue #117) : appelée avec le JWT de l'Admin déjà connecté — c'est cette identité qui prouve
/// son autorisation côté Function, pas de logique de rôle dupliquée ici.
/// </summary>
public sealed class SeasonAnonymizationClient(IEdgeFunctions edgeFunctions)
{
    private const string DefaultErrorMessage = "Impossible d'anonymiser cette Saison. Réessaie dans un instant.";

    public async Task<SeasonAnonymizationResponse> AnonymizeAsync(DateTime seasonStartDate)
    {
        var reply = await edgeFunctions.InvokeAsync<SeasonAnonymizationResponse>(
            "season-anonymization", JsonContent.Create(new { seasonStartDate = seasonStartDate.ToString("yyyy-MM-dd") }));

        return reply.SuccessBody(body => body.Ok)
            ?? new SeasonAnonymizationResponse { Error = reply.ErrorOr(DefaultErrorMessage) };
    }
}

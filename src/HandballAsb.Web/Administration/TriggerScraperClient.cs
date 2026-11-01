using HandballAsb.Web.EdgeFunctions;

namespace HandballAsb.Web.Administration;

/// <summary>
/// Client de l'Edge Function <c>trigger-ffhb-scraper</c> (supabase/functions/trigger-ffhb-scraper,
/// issue #120) : appelée avec le JWT de l'Admin déjà connecté — c'est cette identité qui prouve
/// son autorisation côté Function, pas de logique de rôle dupliquée ici.
/// </summary>
public sealed class TriggerScraperClient(IEdgeFunctions edgeFunctions)
{
    private const string DefaultErrorMessage = "Impossible de relancer l'import FFHB. Réessaie dans un instant.";

    public async Task<TriggerScraperResponse> TriggerAsync()
    {
        var reply = await edgeFunctions.InvokeAsync<TriggerScraperResponse>("trigger-ffhb-scraper", null);

        return reply.SuccessBody(body => body.Ok)
            ?? new TriggerScraperResponse { Error = reply.ErrorOr(DefaultErrorMessage) };
    }
}

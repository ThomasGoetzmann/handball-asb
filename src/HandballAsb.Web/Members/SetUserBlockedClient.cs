using HandballAsb.Web.Caching;
using HandballAsb.Web.EdgeFunctions;
using System.Net.Http.Json;

namespace HandballAsb.Web.Members;

/// <summary>
/// Client de l'Edge Function <c>set-user-blocked</c> (supabase/functions/set-user-blocked, issue #75) :
/// appelée avec le JWT de l'Admin déjà connecté — c'est cette identité qui prouve son autorisation
/// côté Function, pas de logique de rôle dupliquée ici.
/// </summary>
public sealed class SetUserBlockedClient(IEdgeFunctions edgeFunctions, ReferenceDataService referenceData)
{
    private const string DefaultErrorMessage = "Impossible de modifier le Blocage. Réessaie dans un instant.";

    public async Task<SetUserBlockedResponse> SetBlockedAsync(Guid userId, bool blocked)
    {
        var reply = await edgeFunctions.InvokeAsync<SetUserBlockedResponse>("set-user-blocked", JsonContent.Create(new { userId, blocked }));
        if (reply.Reached)
        {
            referenceData.Invalidate();
        }

        return reply.SuccessBody(body => body.Ok)
            ?? new SetUserBlockedResponse { Error = reply.ErrorOr(DefaultErrorMessage) };
    }
}

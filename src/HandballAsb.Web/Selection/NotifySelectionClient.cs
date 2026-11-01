using System.Net.Http.Json;
using HandballAsb.Web.EdgeFunctions;

namespace HandballAsb.Web.Selection;

/// <summary>
/// Client de l'Edge Function <c>notify-selection</c> (supabase/functions/notify-selection, issue
/// #203) : appelée avec le JWT de l'Entraîneur déjà connecté — c'est cette identité qui prouve son
/// autorisation côté Function, pas de logique de rôle dupliquée ici.
/// </summary>
public sealed class NotifySelectionClient(IEdgeFunctions edgeFunctions)
{
    private const string DefaultErrorMessage = "Impossible de notifier les joueurs. Réessaie dans un instant.";

    public async Task<NotifySelectionResponse> NotifyAsync(Guid matchId)
    {
        var reply = await edgeFunctions.InvokeAsync<NotifySelectionResponse>("notify-selection", JsonContent.Create(new { matchId }));

        return reply.SuccessBody(body => body.Message is not null)
            ?? new NotifySelectionResponse { Error = reply.ErrorOr(DefaultErrorMessage) };
    }
}

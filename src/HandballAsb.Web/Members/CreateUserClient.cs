using HandballAsb.Web.Caching;
using HandballAsb.Web.EdgeFunctions;
using System.Net.Http.Json;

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
public sealed class CreateUserClient(IEdgeFunctions edgeFunctions, ReferenceDataService referenceData)
{
    private const string DefaultErrorMessage = "Impossible de créer l'Utilisateur. Réessaie dans un instant.";

    public async Task<CreateUserResponse> CreateAsync(
        string email,
        string displayName,
        IReadOnlyList<Guid> playerTeamIds,
        IReadOnlyList<Guid> coachTeamIds,
        IReadOnlyList<string> globalRoles)
    {
        var reply = await edgeFunctions.InvokeAsync<CreateUserResponse>(
            "create-user", JsonContent.Create(new { email, displayName, playerTeamIds, coachTeamIds, globalRoles }));
        if (reply.Reached)
        {
            referenceData.Invalidate();
        }

        return reply.SuccessBody(body => body.Id is not null)
            ?? new CreateUserResponse { Error = reply.ErrorOr(DefaultErrorMessage) };
    }
}

using HandballAsb.Web.Models;

namespace HandballAsb.Web.Rdv;

/// <summary>
/// Accès aux données des Réponses d'un Rdv : seam de <see cref="RdvResponses"/>, avec l'adapter
/// Supabase en production et un adapter en mémoire en test.
/// </summary>
public interface IRdvResponseStore
{
    /// <summary>L'Utilisateur a-t-il la permission renseigner_presence (Rôle Joueur) sur cette Équipe ?</summary>
    Task<bool> IsActivePlayerAsync(Guid teamId, Guid userId);

    Task<string?> FindTeamNameAsync(Guid teamId);

    Task<ActivePlayers> LoadActivePlayersAsync(Guid teamId);

    Task<ResponseRow?> FindResponseAsync(RdvKind kind, Guid rdvId, Guid userId);

    /// <summary>Réponses de tous ces Rdv, en une requête plutôt qu'une par Rdv.</summary>
    Task<List<ResponseRow>> LoadResponsesAsync(RdvKind kind, IReadOnlyList<Guid> rdvIds);

    /// <summary>
    /// Date de Sélection par Réponse déjà Sélectionnée, parmi celles données — une requête batchée.
    /// </summary>
    Task<Dictionary<Guid, DateTime>> LoadSelectedAtByResponseIdAsync(IReadOnlyList<Guid> responseIds);

    Task InsertResponseAsync(ResponseRow response);

    Task UpdateResponseAsync(ResponseRow response);

    Task DeleteResponseAsync(RdvKind kind, Guid rdvId, Guid userId);

    /// <summary>Supprime la Sélection (Match) attachée à cette Réponse, s'il y en a une.</summary>
    Task DeleteSelectionAsync(Guid responseId);
}

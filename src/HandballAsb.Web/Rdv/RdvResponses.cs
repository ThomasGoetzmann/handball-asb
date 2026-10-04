using HandballAsb.Web.Models;

namespace HandballAsb.Web.Rdv;

/// <summary>
/// Réponses de l'Utilisateur courant à un Rdv, Entraînement ou Match (self uniquement, #20) :
/// règles communes aux deux écrans — Rôle Joueur requis, Rdv « Terminé » figé (issue #138), une
/// seule Réponse par Joueur et par Rdv, Sélection retirée quand un Joueur passe Absent (#89).
/// </summary>
public sealed class RdvResponses
{
    private readonly IRdvResponseStore _store;
    private readonly TimeProvider _clock;

    public RdvResponses(IRdvResponseStore store, TimeProvider? clock = null)
    {
        _store = store;
        _clock = clock ?? TimeProvider.System;
    }

    /// <summary>
    /// Répond Présent/Absent pour l'Utilisateur courant. Réservé au Rôle Joueur
    /// (<see cref="NotAPlayerException"/>), refusé une fois le Rdv « Terminé » à
    /// <paramref name="finishedAt"/> (<see cref="RdvFinishedException"/>) ; nul pour un Match sans
    /// date. <paramref name="resolveRdvIdAsync"/> donne l'id du Rdv, après les gardes : un
    /// Entraînement encore virtuel n'est matérialisé qu'une fois la Réponse autorisée.
    /// </summary>
    public async Task RespondAsync(
        RdvKind kind, Guid teamId, Guid currentUserId, string value, DateTime? finishedAt, Func<Task<Guid>> resolveRdvIdAsync)
    {
        if (!await _store.IsActivePlayerAsync(teamId, currentUserId))
        {
            throw new NotAPlayerException(await _store.FindTeamNameAsync(teamId) ?? "?");
        }

        EnsureNotFinished(finishedAt);

        var rdvId = await resolveRdvIdAsync();
        var existing = await _store.FindResponseAsync(kind, rdvId, currentUserId);
        if (existing is null)
        {
            await _store.InsertResponseAsync(NewResponse(kind, rdvId, currentUserId, value));
            return;
        }

        existing.Value = value;
        await _store.UpdateResponseAsync(existing);

        // Réponse → Absent : la Sélection éventuelle disparaît avec elle (#89), par code
        // applicatif — la ligne `response` n'est pas supprimée ici, contrairement au cas
        // Sans réponse (CancelResponseAsync) où le FK ON DELETE CASCADE suffit.
        if (kind == RdvKind.Match && value == "absent")
        {
            await _store.DeleteSelectionAsync(existing.Id);
        }
    }

    /// <summary>
    /// Annule sa propre Réponse — supprime la ligne (CONTEXT.md, pas de statut "annulé"). Refusé
    /// une fois le Rdv « Terminé » à <paramref name="finishedAt"/> (<see cref="RdvFinishedException"/>).
    /// </summary>
    public async Task CancelResponseAsync(RdvKind kind, Guid rdvId, DateTime? finishedAt, Guid currentUserId)
    {
        EnsureNotFinished(finishedAt);
        await _store.DeleteResponseAsync(kind, rdvId, currentUserId);
    }

    private void EnsureNotFinished(DateTime? finishedAt)
    {
        if (finishedAt is { } at && RdvVisibility.IsPast(at, _clock.GetUtcNow().UtcDateTime))
        {
            throw new RdvFinishedException();
        }
    }

    private static ResponseRow NewResponse(RdvKind kind, Guid rdvId, Guid userId, string value) => new()
    {
        UserId = userId,
        TrainingId = kind == RdvKind.Training ? rdvId : null,
        MatchId = kind == RdvKind.Match ? rdvId : null,
        Value = value,
    };
}

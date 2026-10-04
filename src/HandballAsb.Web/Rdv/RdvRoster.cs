using HandballAsb.Web.Models;

namespace HandballAsb.Web.Rdv;

/// <summary>
/// Réponse résumée d'un participant : la valeur (CONTEXT.md § Réponse) et l'id de la ligne
/// `response`, nécessaire pour retrouver sa Sélection éventuelle (`match_selection.response_id`, #119).
/// </summary>
public readonly record struct ResponseSummary(Guid ResponseId, string Value);

/// <summary>Joueurs actifs d'une Équipe : ceux dont on attend une Réponse (Entraîneur/Admin exclus).</summary>
public sealed record ActivePlayers(IReadOnlyList<Guid> UserIds, IReadOnlyDictionary<Guid, string> DisplayNameByUserId);

public readonly record struct Roster(
    IReadOnlyList<PresentPlayer> Present, IReadOnlyList<string> Absent, IReadOnlyList<string> Unknown);

/// <summary>
/// Répartition des Réponses d'un Rdv (Entraînement ou Match) entre Présent/Absent/Sans réponse.
/// Pure — testée directement en unitaire.
/// </summary>
public static class RdvRoster
{
    /// <summary>
    /// Regroupe les Réponses par Rdv puis par Utilisateur (une requête batchée plutôt qu'une par
    /// Rdv). <paramref name="rdvIdOf"/> donne le Rdv visé par la Réponse (`training_id` ou `match_id`).
    /// </summary>
    public static Dictionary<Guid, Dictionary<Guid, ResponseSummary>> GroupByRdv(
        IReadOnlyList<ResponseRow> responses, Func<ResponseRow, Guid> rdvIdOf)
    {
        var byRdv = new Dictionary<Guid, Dictionary<Guid, ResponseSummary>>();
        foreach (var response in responses)
        {
            var rdvId = rdvIdOf(response);
            if (!byRdv.TryGetValue(rdvId, out var byUser))
            {
                byUser = [];
                byRdv[rdvId] = byUser;
            }

            // UserId non-null : n'agit que sur des Rdv à venir, jamais anonymisés
            // (issue #117, réservé aux Saisons passées).
            byUser[response.UserId!.Value] = new ResponseSummary(response.Id, response.Value);
        }

        return byRdv;
    }

    /// <summary>
    /// Répartition des Joueurs actifs entre Présent/Absent/Sans réponse, chaque liste triée par
    /// ordre alphabétique pour l'affichage (issue tri alphabétique) — y compris la scission
    /// Sélectionnés/non-sélectionnés de <see cref="Components.Matches.MatchCard"/>, qui filtre
    /// <see cref="Roster.Present"/> déjà trié.
    /// </summary>
    public static Roster Build(
        ActivePlayers players,
        IReadOnlyDictionary<Guid, ResponseSummary> responsesByUserId,
        IReadOnlyDictionary<Guid, DateTime> selectedAtByResponseId)
    {
        var present = new List<PresentPlayer>();
        var absent = new List<string>();
        var unknown = new List<string>();
        foreach (var userId in players.UserIds)
        {
            var name = players.DisplayNameByUserId.GetValueOrDefault(userId, "?");
            if (!responsesByUserId.TryGetValue(userId, out var response))
            {
                unknown.Add(name);
            }
            else if (response.Value == "present")
            {
                var isSelected = selectedAtByResponseId.TryGetValue(response.ResponseId, out var selectedAt);
                present.Add(new PresentPlayer(userId, response.ResponseId, name, isSelected, isSelected ? selectedAt : null));
            }
            else
            {
                absent.Add(name);
            }
        }

        return new Roster(
            present.OrderBy(p => p.Name, StringComparer.Ordinal).ToList(),
            absent.OrderBy(name => name, StringComparer.Ordinal).ToList(),
            unknown.OrderBy(name => name, StringComparer.Ordinal).ToList());
    }
}

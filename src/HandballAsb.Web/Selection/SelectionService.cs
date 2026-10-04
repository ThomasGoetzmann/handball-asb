using HandballAsb.Web.Auth;
using HandballAsb.Web.Caching;
using HandballAsb.Web.Matches;
using HandballAsb.Web.Models;
using HandballAsb.Web.Rdv;
using Supabase.Postgrest;

namespace HandballAsb.Web.Selection;

/// <summary>
/// Sélection d'un Match (CONTEXT.md, issues #118/#119) : Présents sélectionnables, Double
/// sélection (#170), droits de l'Entraîneur et figement une fois le Match passé. Indépendant du
/// cache de la liste des Matchs, qu'il invalide après chaque écriture.
/// </summary>
public sealed class SelectionService
{
    private readonly Supabase.Client _client;
    private readonly PermissionChecker _permissionChecker;
    private readonly ReferenceDataService _referenceData;
    private readonly IRdvResponseStore _store;
    private readonly RdvListCache<MatchCardViewModel> _matchListCache;

    public SelectionService(
        Supabase.Client client, PermissionChecker permissionChecker, ReferenceDataService referenceData,
        IRdvResponseStore store, RdvListCache<MatchCardViewModel> matchListCache)
    {
        _client = client;
        _permissionChecker = permissionChecker;
        _referenceData = referenceData;
        _store = store;
        _matchListCache = matchListCache;
    }

    /// <summary>
    /// L'Utilisateur courant peut-il gérer la Sélection de ce Match (gerer_selection_match) ?
    /// Contrairement aux autres actions de gestion d'Équipe/Rdv, l'Admin n'a PAS cette permission
    /// (résolution #145 : décision de coaching, pas d'administration) — jamais la même chose que
    /// <see cref="Trainings.TrainingService.IsCoachOrAdminAsync"/> (gerer_rdv) depuis la migration RBAC.
    /// </summary>
    public Task<bool> CanManageSelectionAsync(Guid teamId, Guid userId) =>
        _permissionChecker.HasPermissionAsync(userId, "gerer_selection_match", teamId);

    /// <summary>
    /// Présents au Match donné, avec leur état de Sélection (#118/#119) — doit fonctionner même pour
    /// un Match passé, hors de l'horizon affiché sur l'écran Match.
    /// </summary>
    public async Task<IReadOnlyList<PresentPlayer>> LoadPresentPlayersAsync(Guid matchId, Guid teamId)
    {
        var playersTask = _store.LoadActivePlayersAsync(teamId);
        var responsesTask = _store.LoadResponsesAsync(RdvKind.Match, [matchId]);
        await Task.WhenAll(playersTask, responsesTask);

        var activePlayerUserIds = playersTask.Result.UserIds.ToHashSet();
        var displayNameByUserId = playersTask.Result.DisplayNameByUserId;
        var presentResponses = responsesTask.Result
            .Where(r => r.Value == "present" && activePlayerUserIds.Contains(r.UserId!.Value))
            .ToList();

        var selectedAtByResponseId = await _store.LoadSelectedAtByResponseIdAsync(presentResponses.Select(r => r.Id).ToList());

        var players = presentResponses
            .Select(r =>
            {
                var isSelected = selectedAtByResponseId.TryGetValue(r.Id, out var selectedAt);
                return new PresentPlayer(
                    r.UserId!.Value,
                    r.Id,
                    displayNameByUserId.GetValueOrDefault(r.UserId!.Value, "?"),
                    isSelected,
                    isSelected ? selectedAt : null);
            })
            .ToList();

        return SortPresentPlayersByName(players);
    }

    /// <summary>
    /// Tri par ordre alphabétique des Présents pour l'affichage (issue tri alphabétique). Le rang de
    /// Sélection (badge, voir MatchSelection.razor) reste basé sur <c>SelectedAt</c>, indépendant de
    /// cet ordre d'affichage. Pure — testée directement en unitaire.
    /// </summary>
    internal static List<PresentPlayer> SortPresentPlayersByName(List<PresentPlayer> players) =>
        players.OrderBy(p => p.Name, StringComparer.Ordinal).ToList();

    /// <summary>
    /// Double sélection (CONTEXT.md, issue #170) pour l'écran de Sélection : pour chaque Présent,
    /// les autres Matchs de la même Équipe (Compétition différente) où il est déjà Sélectionné le
    /// même weekend que <paramref name="currentMatch"/>.
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<DoubleSelectionConflict>>> LoadDoubleSelectionConflictsAsync(MatchRow currentMatch)
    {
        if (currentMatch.StartsAt is null)
        {
            return new Dictionary<Guid, IReadOnlyList<DoubleSelectionConflict>>();
        }

        var otherMatches = (await _client.From<MatchRow>().Where(m => m.TeamId == currentMatch.TeamId).Get()).Models
            .Select(m => m.FixTimestamps())
            .Where(m => m.Id != currentMatch.Id)
            .ToList();

        var competitionsTask = _referenceData.LoadCompetitionsAsync(currentMatch.TeamId);
        var responsesTask = _store.LoadResponsesAsync(RdvKind.Match, otherMatches.Select(m => m.Id).ToList());
        await Task.WhenAll(competitionsTask, responsesTask);

        var competitionLabelById = competitionsTask.Result.ToDictionary(c => c.Id, c => c.Label);
        var presentResponses = responsesTask.Result.Where(r => r.Value == "present").ToList();

        var selectedAtByResponseId = await _store.LoadSelectedAtByResponseIdAsync(presentResponses.Select(r => r.Id).ToList());

        var selectedUserIdsByMatchId = presentResponses
            .Where(r => selectedAtByResponseId.ContainsKey(r.Id))
            .GroupBy(r => r.MatchId!.Value)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<Guid>)g.Select(r => r.UserId!.Value).ToList());

        return FindDoubleSelectionConflicts(currentMatch, otherMatches, competitionLabelById, selectedUserIdsByMatchId);
    }

    /// <summary>
    /// Coche/décoche un Présent dans la Sélection (#118) — écriture immédiate en base, pas de
    /// brouillon, une ligne `match_selection` par Réponse Présent sélectionnée.
    /// </summary>
    public async Task SetSelectedAsync(Guid responseId, bool selected, Guid currentUserId)
    {
        if (selected)
        {
            await _client.From<MatchSelectionRow>().Insert(new MatchSelectionRow
            {
                ResponseId = responseId,
                SelectedBy = currentUserId,
            });
        }
        else
        {
            await _client.From<MatchSelectionRow>().Where(s => s.ResponseId == responseId).Delete();
        }

        _matchListCache.Clear();
    }

    /// <summary>
    /// Écran de Sélection (#118) accessible : Match daté et non annulé — sinon redirection vers
    /// <c>/matchs</c>. Le Rôle Entraîneur est vérifié à part (<see cref="CanManageSelectionAsync"/>),
    /// pas une propriété du Match. Pure — testée directement en unitaire.
    /// </summary>
    internal static bool CanAccessSelectionScreen(bool cancelled, DateTime? startsAt) =>
        !cancelled && startsAt is not null;

    /// <summary>
    /// La Sélection est-elle figée (#89) ? Vrai une fois le Match passé — même logique que les
    /// Réponses/Entraînements passés. Pure — testée directement en unitaire.
    /// </summary>
    internal static bool IsSelectionReadOnly(DateTime startsAt, DateTime now) => startsAt <= now;

    /// <summary>
    /// Double sélection (CONTEXT.md, issue #170) : pour chaque Joueur, les autres Matchs de la même
    /// Équipe (Compétition différente) où il est déjà Sélectionné le même weekend que
    /// <paramref name="currentMatch"/>. Pure — testée directement en unitaire.
    /// </summary>
    internal static Dictionary<Guid, IReadOnlyList<DoubleSelectionConflict>> FindDoubleSelectionConflicts(
        MatchRow currentMatch,
        IReadOnlyList<MatchRow> otherMatchesSameTeam,
        IReadOnlyDictionary<Guid, string> competitionLabelById,
        IReadOnlyDictionary<Guid, IReadOnlyList<Guid>> selectedUserIdsByMatchId)
    {
        var conflictsByUserId = new Dictionary<Guid, List<DoubleSelectionConflict>>();
        var candidates = otherMatchesSameTeam.Where(m =>
            !m.Cancelled
            && m.CompetitionId != currentMatch.CompetitionId
            && m.StartsAt is not null
            && ParisCalendar.IsSameWeekend(m.StartsAt.Value, currentMatch.StartsAt!.Value));

        foreach (var candidate in candidates)
        {
            if (!selectedUserIdsByMatchId.TryGetValue(candidate.Id, out var selectedUserIds))
            {
                continue;
            }

            var conflict = new DoubleSelectionConflict(
                competitionLabelById.GetValueOrDefault(candidate.CompetitionId, "?"), candidate.StartsAt!.Value);
            foreach (var userId in selectedUserIds)
            {
                if (!conflictsByUserId.TryGetValue(userId, out var conflicts))
                {
                    conflicts = [];
                    conflictsByUserId[userId] = conflicts;
                }

                conflicts.Add(conflict);
            }
        }

        return conflictsByUserId.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<DoubleSelectionConflict>)kv.Value);
    }

    public readonly record struct DoubleSelectionConflict(string CompetitionLabel, DateTime StartsAt);

    /// <summary>
    /// Texte copié pour le partage WhatsApp de la Sélection (variante C retenue, issue #90) — en-tête
    /// sobre (adversaire, date/heure, lieu) puis liste numérotée des Sélectionnés. StartsAtParis est
    /// déjà converti à l'heure de Paris par l'appelant (même convention que MatchCard.FormatDate).
    /// Pure — testée directement en unitaire.
    /// </summary>
    internal static string BuildSelectionCopyText(
        string? opponent, DateTime startsAtParis, string? location, IReadOnlyList<string> selectedNames)
    {
        var lines = new List<string>
        {
            $"Sélection – Match vs {opponent ?? "Adversaire à confirmer"}",
            $"{ParisCalendar.FormatDay(startsAtParis)}, {ParisCalendar.FormatTime(startsAtParis)}",
        };
        if (location is not null)
        {
            lines.Add(location);
        }

        lines.Add("");
        lines.AddRange(selectedNames.Select((name, index) => $"{index + 1}. {name}"));

        return string.Join('\n', lines);
    }
}

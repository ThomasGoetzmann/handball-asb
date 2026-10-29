using HandballAsb.Web.Auth;
using HandballAsb.Web.Caching;
using HandballAsb.Web.Models;
using HandballAsb.Web.Rdv;

namespace HandballAsb.Web.Trainings;

/// <summary>
/// Écran Entraînement (issues #11 et #6) : calcule les occurrences virtuelles depuis
/// `recurring_slot`, les fusionne avec les Entraînements déjà matérialisés, agrège les Réponses,
/// matérialise à la première Réponse et gère les Réponses elles-mêmes (self uniquement, #20).
/// </summary>
public sealed class TrainingService
{
    // Pas de préférence utilisateur pour l'horizon Entraînement (contrairement au Match, #28) :
    // fenêtre fixe.
    private static readonly int HorizonDays = 21;

    // Motif appliqué quand l'Entraîneur/Admin n'en saisit aucun (spec issue #94) — jamais affiché
    // en suffixe du badge "Annulé" (voir ResolveCancellationReason).
    private const string DefaultCancellationReason = "Entraînement annulé";

    private readonly Supabase.Client _client;
    private readonly ReferenceDataService _referenceData;
    private readonly RdvResponses _responses;
    private readonly IRdvResponseStore _store;
    private readonly RdvListCache<TrainingCardViewModel> _listCache;
    private readonly ILogger<TrainingService> _logger;
    private readonly TimeProvider _time;

    public TrainingService(
        Supabase.Client client, ReferenceDataService referenceData, RdvResponses responses, IRdvResponseStore store,
        RdvListCache<TrainingCardViewModel> listCache, ILogger<TrainingService> logger, TimeProvider time)
    {
        _client = client;
        _referenceData = referenceData;
        _responses = responses;
        _store = store;
        _listCache = listCache;
        _logger = logger;
        _time = time;
    }

    /// <summary>
    /// Entraînements de l'écran Entraînement : ceux de l'Équipe choisie, ou de toutes les Équipes
    /// visibles pour « Tous » (issue #159), triés ensemble par date.
    /// </summary>
    public async Task<IReadOnlyList<TrainingCardViewModel>> LoadForSelectionAsync(
        IReadOnlyList<TeamOption> teamOptions, Guid? selectedTeamId, Guid currentUserId, PastRdvVisibilityPreference pastVisibility)
    {
        // Une Équipe par chargement, en parallèle.
        var cardsByTeam = await Task.WhenAll(
            TeamIdsToLoad(teamOptions, selectedTeamId).Select(teamId => LoadUpcomingAsync(teamId, currentUserId, pastVisibility)));
        return cardsByTeam.SelectMany(c => c).OrderBy(c => c.StartsAt).ToList();
    }

    /// <summary>
    /// Équipes à charger : l'Équipe choisie seule, ou chaque Équipe visible pour « Tous » — jamais de
    /// repli sur une seule Équipe implicite dès qu'il y en a plusieurs (issue #159). Pure — testée
    /// directement en unitaire.
    /// </summary>
    internal static IReadOnlyList<Guid> TeamIdsToLoad(IReadOnlyList<TeamOption> teamOptions, Guid? selectedTeamId) =>
        teamOptions.Where(t => selectedTeamId is null || t.TeamId == selectedTeamId).Select(t => t.TeamId).ToList();

    public Task<IReadOnlyList<TrainingCardViewModel>> LoadUpcomingAsync(
        Guid teamId, Guid currentUserId, PastRdvVisibilityPreference pastVisibility) =>
        _listCache.GetOrLoadAsync(teamId, currentUserId, pastVisibility, () => BuildUpcomingAsync(teamId, currentUserId, pastVisibility));

    private async Task<IReadOnlyList<TrainingCardViewModel>> BuildUpcomingAsync(
        Guid teamId, Guid currentUserId, PastRdvVisibilityPreference pastVisibility)
    {
        var now = _time.GetUtcNow().UtcDateTime;
        var nowParis = ParisCalendar.FromUtc(now);
        var horizonEndDate = nowParis.Date.AddDays(HorizonDays);

        // Requêtes indépendantes : en parallèle plutôt qu'awaited en série.
        var slotsTask = _client.From<RecurringSlotRow>().Where(s => s.TeamId == teamId).Get();
        var cancellationsTask = _client.From<TrainingCancellationRow>().Where(c => c.TeamId == teamId).Get();
        var trainingsTask = _client.From<TrainingRow>().Where(t => t.TeamId == teamId).Get();
        // Roster présent/absent/sans réponse : Joueurs uniquement
        // (Entraîneur/Admin exclus, ils ne s'auto-déclarent jamais — voir NotAPlayerException).
        var playersTask = _store.LoadActivePlayersAsync(teamId);
        await Task.WhenAll(slotsTask, cancellationsTask, trainingsTask, playersTask);

        var slots = slotsTask.Result.Models;
        var cancellations = cancellationsTask.Result.Models;
        var trainings = trainingsTask.Result.Models.ToList();

        var occurrences = ComputeOccurrences(slots, cancellations, trainings, nowParis, horizonEndDate, pastVisibility)
            .OrderBy(o => o.StartsAt)
            .ToList();

        // Une seule requête batchée par IDs d'Entraînement matérialisé plutôt qu'une par occurrence.
        var responsesByTraining = RdvRoster.GroupByRdv(
            await _store.LoadResponsesAsync(RdvKind.Training, occurrences.Where(o => o.Materialized is not null).Select(o => o.Materialized!.Id).ToList()),
            r => r.TrainingId!.Value);

        var cards = new List<TrainingCardViewModel>();
        foreach (var occurrence in occurrences)
        {
            var responsesByUserId = occurrence.Materialized is { } materialized
                ? responsesByTraining.GetValueOrDefault(materialized.Id) ?? []
                : new Dictionary<Guid, ResponseSummary>();
            var roster = RdvRoster.Build(playersTask.Result, responsesByUserId, new Dictionary<Guid, DateTime>());

            var cancelled = occurrence.Materialized?.Cancelled ?? false;
            var cancellationReason = cancelled
                ? ResolveCancellationReason(
                    cancellations, ParisCalendar.DateOf(occurrence.StartsAt))
                : null;

            cards.Add(new TrainingCardViewModel(
                teamId,
                occurrence.Materialized?.Id,
                occurrence.StartsAt,
                occurrence.EndsAt,
                cancelled,
                RdvVisibility.IsPast(occurrence.EndsAt, now),
                occurrence.Materialized?.Source,
                roster.Present.Select(p => p.Name).ToList(),
                roster.Absent,
                roster.Unknown,
                responsesByUserId.TryGetValue(currentUserId, out var myResponse) ? myResponse.Value : null,
                cancellationReason,
                occurrence.Materialized?.Label));
        }

        return cards;
    }

    /// <summary>
    /// Répond Présent/Absent pour l'Utilisateur courant (self uniquement, #20).
    /// Réservé au Rôle Joueur (voir <see cref="NotAPlayerException"/>) ; refusé une fois
    /// l'Entraînement « Terminé » (voir <see cref="RdvFinishedException"/>, issue #138) ;
    /// matérialise l'Entraînement d'abord si l'occurrence est encore virtuelle (issue #11).
    /// </summary>
    public async Task RespondAsync(Guid teamId, TrainingCardViewModel occurrence, Guid currentUserId, string value)
    {
        await _responses.RespondAsync(
            RdvKind.Training, teamId, currentUserId, value, occurrence.EndsAt,
            async () => occurrence.TrainingId
                ?? (await MaterializeAsync(teamId, occurrence.StartsAt, occurrence.EndsAt)).Id);
        _listCache.Clear();
    }

    /// <summary>
    /// Crée un Rdv manuel (Entraîneur/Admin, issue #27, source=manual) — RLS
    /// (<c>training_insert_member_or_coach</c>) revalide déjà le Rôle côté serveur.
    /// </summary>
    public async Task CreateManualAsync(Guid teamId, DateTime startsAt, DateTime endsAt, string? label)
    {
        await _client.From<TrainingRow>().Insert(BuildManualTraining(teamId, startsAt, endsAt, label));
        _listCache.Clear();
    }

    /// <summary>Ligne `training` par id, pour préremplir le formulaire de modification (issue #27).</summary>
    public async Task<TrainingRow?> LoadTrainingAsync(Guid trainingId)
    {
        var training = await _client.From<TrainingRow>().Where(t => t.Id == trainingId).Single();
        return training;
    }

    /// <summary>
    /// Modifie les horaires d'un Entraînement déjà créé, manuel ou non (Entraîneur/Admin, issue
    /// #27/#85) — RLS (<c>training_update_coach</c>) revalide déjà le Rôle côté serveur, sans
    /// distinction de source.
    /// </summary>
    public async Task UpdateManualAsync(Guid trainingId, DateTime startsAt, DateTime endsAt, string? label)
    {
        var training = await _client.From<TrainingRow>().Where(t => t.Id == trainingId).Single()
            ?? throw new InvalidOperationException($"Entraînement {trainingId} introuvable.");

        var updated = ApplyManualUpdate(training, startsAt, endsAt, label);
        await _client.From<TrainingRow>().Where(t => t.Id == trainingId).Update(updated);
        _listCache.Clear();
    }

    /// <summary>
    /// Supprime réellement un Entraînement manuel (Entraîneur/Admin, issue #27) — contrairement à
    /// l'Annulation (cancelled=true), retire complètement la ligne ; réservé aux lignes
    /// source=manual, RLS (<c>training_delete_coach_manual</c>) revalide déjà Rôle et source côté
    /// serveur. Les Réponses déjà données disparaissent avec (ON DELETE CASCADE, même migration).
    /// </summary>
    public async Task DeleteManualAsync(Guid trainingId)
    {
        var training = await _client.From<TrainingRow>().Where(t => t.Id == trainingId).Single()
            ?? throw new InvalidOperationException($"Entraînement {trainingId} introuvable.");

        if (!TrainingSource.IsCreatedManually(training.Source))
        {
            throw new InvalidOperationException("Seul un Entraînement manuel peut être supprimé.");
        }

        await _client.From<TrainingRow>().Where(t => t.Id == trainingId).Delete();
        _listCache.Clear();
    }

    /// <summary>
    /// Annule sa propre Réponse — supprime la ligne (spec CONTEXT.md, pas de statut "annulé").
    /// Refusé une fois l'Entraînement « Terminé » (<see cref="RdvFinishedException"/>, issue #138).
    /// </summary>
    public async Task CancelResponseAsync(Guid trainingId, DateTime endsAt, Guid currentUserId)
    {
        await _responses.CancelResponseAsync(RdvKind.Training, trainingId, endsAt, currentUserId);
        _listCache.Clear();
    }

    /// <summary>
    /// Équipe cible du bouton "+ Créer un Entraînement" (issue #159) : jamais de repli implicite
    /// sur une Équipe non choisie explicitement dès qu'il y a ambiguïté — soit une seule Équipe
    /// coachable existe (aucun choix à faire), soit une Équipe précise est déjà sélectionnée via
    /// les chips ; sinon (Tous + plusieurs Équipes coachables) le bouton reste caché, voir
    /// Trainings.razor. Pure — testée directement en unitaire.
    /// </summary>
    internal static Guid? ResolveCreateTargetTeamId(IReadOnlyList<TeamOption> teams, Guid? selectedTeamId)
    {
        if (selectedTeamId is { } id)
        {
            return teams.FirstOrDefault(t => t.TeamId == id) is { IsCoachOrAdmin: true } selected ? selected.TeamId : null;
        }

        var coachableTeams = teams.Where(t => t.IsCoachOrAdmin).ToList();
        return coachableTeams.Count == 1 ? coachableTeams[0].TeamId : null;
    }

    /// <summary>
    /// Annulation ponctuelle ou de période (issue #11) : insère la plage, marque
    /// cancelled=true tout Entraînement déjà matérialisé qui y tombe (jamais supprimé — préserve
    /// les Réponses déjà données), et matérialise directement (déjà cancelled=true) toute
    /// occurrence encore virtuelle dans la plage — sinon elle disparaîtrait purement et simplement
    /// de la liste au lieu de rester visible, grisée et rétablissable par l'Entraîneur/Admin.
    /// L'auteur (<paramref name="createdByUserId"/>) est toujours déduit de la session courante,
    /// jamais saisi librement.
    /// </summary>
    public async Task CreateCancellationAsync(
        Guid teamId, DateTime startDate, DateTime endDate, string? reason, Guid createdByUserId)
    {
        if (startDate.Date > endDate.Date)
        {
            throw new ArgumentException("La date de fin doit être égale ou postérieure à la date de début.", nameof(endDate));
        }

        var cancellation = new TrainingCancellationRow
        {
            TeamId = teamId,
            StartDate = startDate.Date,
            EndDate = endDate.Date,
            Reason = string.IsNullOrWhiteSpace(reason) ? DefaultCancellationReason : reason.Trim(),
            CreatedBy = createdByUserId,
        };
        await _client.From<TrainingCancellationRow>().Insert(cancellation);

        var trainings = (await _client.From<TrainingRow>().Where(t => t.TeamId == teamId).Get()).Models.ToList();
        foreach (var training in TrainingsToCancel(trainings, cancellation.StartDate, cancellation.EndDate))
        {
            training.Cancelled = true;
            await _client.From<TrainingRow>().Where(t => t.Id == training.Id).Update(training);
        }

        var slots = (await _client.From<RecurringSlotRow>().Where(s => s.TeamId == teamId).Get()).Models;
        var materializedStartsAt = trainings.Select(t => t.StartsAt).ToHashSet();
        foreach (var (startsAtUtc, endsAtUtc) in ComputeSlotOccurrencesInRange(slots, cancellation.StartDate, cancellation.EndDate))
        {
            if (!materializedStartsAt.Contains(startsAtUtc))
            {
                await MaterializeAsync(teamId, startsAtUtc, endsAtUtc, cancelled: true);
            }
        }

        _listCache.Clear();
    }

    /// <summary>
    /// Rétablit un Entraînement matérialisé marqué cancelled=true (retour arrière depuis la carte,
    /// Entraîneur/Admin). Ne touche jamais à la ligne `training_cancellation` d'origine : elle ne
    /// sert qu'à bloquer la génération virtuelle, jamais revérifiée pour un Entraînement déjà
    /// matérialisé (voir <see cref="ComputeOccurrences"/>), donc son maintien est sans effet ici.
    /// </summary>
    public async Task RestoreTrainingAsync(Guid trainingId)
    {
        var training = await _client.From<TrainingRow>().Where(t => t.Id == trainingId).Single()
            ?? throw new InvalidOperationException($"Entraînement {trainingId} introuvable.");

        training.Cancelled = false;
        await _client.From<TrainingRow>().Where(t => t.Id == trainingId).Update(training);

        _listCache.Clear();
    }

    /// <summary>
    /// Construit la ligne `training` d'un Rdv manuel (Entraîneur/Admin, issue #27, source=manual).
    /// Pure — testée directement en unitaire.
    /// </summary>
    internal static TrainingRow BuildManualTraining(Guid teamId, DateTime startsAt, DateTime endsAt, string? label)
    {
        ValidateManualTimes(startsAt, endsAt);

        return new TrainingRow
        {
            TeamId = teamId,
            StartsAt = startsAt,
            EndsAt = endsAt,
            Source = TrainingSource.Manual,
            Cancelled = false,
            Label = NormalizeLabel(label),
        };
    }

    /// <summary>
    /// Modifie les horaires d'un Entraînement déjà créé (Entraîneur/Admin) — disponible pour tout
    /// Entraînement, manuel ou auto-généré (issue #85 : "Modifier" toujours visible), en le faisant
    /// basculer en source=manual : une fois corrigée, la ligne n'est plus jamais écrasée par une
    /// régénération automatique (issue #7). Pure — testée directement en unitaire.
    /// </summary>
    internal static TrainingRow ApplyManualUpdate(TrainingRow training, DateTime startsAt, DateTime endsAt, string? label)
    {
        ValidateManualTimes(startsAt, endsAt);

        training.StartsAt = startsAt;
        training.EndsAt = endsAt;
        training.Source = TrainingSource.Manual;
        training.Label = NormalizeLabel(label);
        return training;
    }

    internal const int MaxLabelLength = 60;

    // Espaces retirés, vide ou blanc = pas de Libellé.
    internal static string? NormalizeLabel(string? label)
    {
        var trimmed = label?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (trimmed.Length > MaxLabelLength)
        {
            throw new ArgumentException($"Le libellé ne doit pas dépasser {MaxLabelLength} caractères.", nameof(label));
        }

        return trimmed;
    }

    private static void ValidateManualTimes(DateTime startsAt, DateTime endsAt)
    {
        if (endsAt <= startsAt)
        {
            throw new ArgumentException("L'heure de fin doit être postérieure à l'heure de début.", nameof(endsAt));
        }
    }

    private async Task<TrainingRow> MaterializeAsync(Guid teamId, DateTime startsAt, DateTime endsAt, bool cancelled = false)
    {
        try
        {
            var inserted = await _client.From<TrainingRow>().Insert(new TrainingRow
            {
                TeamId = teamId,
                StartsAt = startsAt,
                EndsAt = endsAt,
                Source = TrainingSource.AutoSlot,
                Cancelled = cancelled,
            });
            return inserted.Models.Single();
        }
        catch (Exception ex)
        {
            // Contrainte unique (team_id, starts_at) : concurrence, quelqu'un d'autre a matérialisé
            // cet Entraînement entre-temps. On récupère sa ligne — jamais d'upsert,
            // ça effacerait un cancelled=true posé entre-temps par un Entraîneur.
            var existing = await _client.From<TrainingRow>()
                .Where(t => t.TeamId == teamId && t.StartsAt == startsAt)
                .Single();
            if (existing is null)
            {
                _logger.LogError(ex, "Échec de matérialisation de l'Entraînement {TeamId}/{StartsAt}.", teamId, startsAt);
                throw;
            }

            return existing;
        }
    }

    /// <summary>
    /// Calcule les occurrences virtuelles depuis les Créneaux récurrents, en excluant les plages
    /// annulées sans ligne déjà matérialisée, et les fusionne avec les Entraînements matérialisés
    /// de la fenêtre (issue #11). Pure — testée directement en unitaire.
    /// </summary>
    internal static List<(DateTime StartsAt, DateTime EndsAt, TrainingRow? Materialized)> ComputeOccurrences(
        IReadOnlyList<RecurringSlotRow> slots,
        IReadOnlyList<TrainingCancellationRow> cancellations,
        IReadOnlyList<TrainingRow> trainings,
        DateTime nowParis,
        DateTime horizonEndDateParis,
        PastRdvVisibilityPreference pastVisibility)
    {
        var materializedByStartsAt = trainings.ToDictionary(t => t.StartsAt);
        var result = new List<(DateTime, DateTime, TrainingRow?)>();

        // Boucle bornée à partir d'aujourd'hui (nowParis.Date) : aucune date générée ici n'est
        // jamais antérieure à aujourd'hui, donc jamais masquable par la préférence "Cacher les rdv
        // passés" (délai minimal d'un jour, issue #137) — pas de vérification à faire ici. Un
        // Créneau du jour déjà commencé reste donc affiché (état "Terminé" une fois son heure de
        // fin dépassée, calculé par LoadUpcomingAsync).
        for (var date = nowParis.Date; date <= horizonEndDateParis; date = date.AddDays(1))
        {
            foreach (var slot in slots)
            {
                if ((int)date.DayOfWeek != slot.Weekday)
                {
                    continue;
                }

                var startsAtParis = date + slot.StartTime;
                var endsAtParis = date + slot.EndTime;
                var startsAtUtc = ParisCalendar.ToUtc(startsAtParis);
                var endsAtUtc = ParisCalendar.ToUtc(endsAtParis);

                if (materializedByStartsAt.TryGetValue(startsAtUtc, out var materialized))
                {
                    result.Add((startsAtUtc, endsAtUtc, materialized));
                    continue;
                }

                var cancelled = cancellations.Any(c => date.Date >= c.StartDate.Date && date.Date <= c.EndDate.Date);
                if (cancelled)
                {
                    // Bloque seulement la génération virtuelle, pas les Entraînements déjà matérialisés.
                    continue;
                }

                result.Add((startsAtUtc, endsAtUtc, null));
            }
        }

        // Un Rdv manuel (issue #27) ne correspond en général à aucun Créneau récurrent : sans ce
        // second passage, la boucle ci-dessus (qui ne parcourt que les Créneaux) ne l'inclurait
        // jamais dans le résultat, quel que soit le cache. Contrairement à la boucle ci-dessus, un
        // Entraînement manuel peut être daté dans le passé (pas de borne basse sur `trainings`) :
        // la préférence "Cacher les rdv passés" s'applique donc ici (issue #137).
        var includedStartsAt = result.Select(o => o.Item1).ToHashSet();
        foreach (var training in trainings)
        {
            if (includedStartsAt.Contains(training.StartsAt))
            {
                continue;
            }

            var startsAtParis = ParisCalendar.FromUtc(training.StartsAt);
            if (RdvVisibility.IsHidden(startsAtParis.Date, nowParis.Date, pastVisibility) || startsAtParis.Date > horizonEndDateParis)
            {
                continue;
            }

            result.Add((training.StartsAt, training.EndsAt, training));
        }

        return result;
    }

    /// <summary>
    /// Occurrences du Créneau récurrent (date + heure, converties en UTC) comprises dans une plage
    /// de dates données (bornes incluses) — sans exclusion "déjà commencé" contrairement à
    /// <see cref="ComputeOccurrences"/> : sert à matérialiser une annulation sur sa plage complète,
    /// indépendamment de l'heure courante. Pure — testée directement en unitaire.
    /// </summary>
    internal static List<(DateTime StartsAtUtc, DateTime EndsAtUtc)> ComputeSlotOccurrencesInRange(
        IReadOnlyList<RecurringSlotRow> slots, DateTime startDate, DateTime endDate)
    {
        var result = new List<(DateTime, DateTime)>();

        for (var date = startDate.Date; date <= endDate.Date; date = date.AddDays(1))
        {
            foreach (var slot in slots)
            {
                if ((int)date.DayOfWeek != slot.Weekday)
                {
                    continue;
                }

                result.Add((ParisCalendar.ToUtc(date + slot.StartTime), ParisCalendar.ToUtc(date + slot.EndTime)));
            }
        }

        return result;
    }

    /// <summary>
    /// Motif d'Annulation à afficher pour une occurrence annulée à cette date (spec issue #114),
    /// parmi les Annulations déjà chargées de l'Équipe. Pure — testée directement en unitaire.
    /// </summary>
    internal static string? ResolveCancellationReason(
        IReadOnlyList<TrainingCancellationRow> cancellations, DateTime startsAtDateParis)
    {
        var mostRecent = cancellations
            .Where(c => startsAtDateParis >= c.StartDate.Date && startsAtDateParis <= c.EndDate.Date)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefault();
        if (mostRecent is null)
        {
            return null;
        }

        return mostRecent.Reason == DefaultCancellationReason ? null : mostRecent.Reason;
    }

    /// <summary>
    /// Sélectionne, parmi les Entraînements déjà matérialisés, ceux qui tombent dans une plage
    /// d'annulation et ne sont pas déjà cancelled=true (issue #11). Pure — testée directement en unitaire.
    /// </summary>
    internal static List<TrainingRow> TrainingsToCancel(
        IReadOnlyList<TrainingRow> trainings, DateTime startDate, DateTime endDate)
    {
        return trainings
            .Where(t => !t.Cancelled)
            .Where(t =>
            {
                var startsAtDateParis = ParisCalendar.DateOf(t.StartsAt);
                return startsAtDateParis >= startDate.Date && startsAtDateParis <= endDate.Date;
            })
            .ToList();
    }
}

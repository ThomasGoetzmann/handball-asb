using HandballAsb.Web.Models;
using Microsoft.Extensions.Logging;

namespace HandballAsb.Web.Trainings;

/// <summary>
/// Écran Entraînement (spec §4, §7.1) : calcule les occurrences virtuelles depuis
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

    // internal : réutilisé par TrainingCard pour l'affichage (conversion UTC -> Europe/Paris),
    // une seule résolution de fuseau pour tout l'écran.
    internal static readonly TimeZoneInfo ParisTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly Supabase.Client _client;
    private readonly ILogger<TrainingService> _logger;

    // TrainingService est Scoped, donc une seule instance pour toute la session (pas de scope par
    // requête en Blazor WebAssembly) : ce cache survit à la navigation entre Entraînement et Match,
    // et évite de tout recharger à chaque fois. Invalidé par les méthodes qui écrivent ci-dessous,
    // et par sa propre expiration (CacheTtl) : sinon la Réponse d'un coéquipier resterait invisible
    // tant qu'on ne déclenche pas soi-même une écriture.
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(30);
    private (Guid TeamId, Guid UserId, PastRdvVisibilityPreference PastVisibility, DateTime CachedAt, IReadOnlyList<TrainingCardViewModel> Cards)? _upcomingCache;

    public TrainingService(Supabase.Client client, ILogger<TrainingService> logger)
    {
        _client = client;
        _logger = logger;
    }

    /// <summary>
    /// Équipe courante de l'Utilisateur : sa propre Adhésion active, ou à défaut la seule Équipe
    /// du Club (repli pour un Admin sans Adhésion — v1 n'a qu'une Équipe, spec §1).
    /// </summary>
    public async Task<Guid?> ResolveCurrentTeamIdAsync(Guid userId)
    {
        var memberships = await _client.From<MembershipRow>().Where(m => m.UserId == userId).Get();
        var activeMembership = memberships.Models.FirstOrDefault(m => m.EndDate is null);
        if (activeMembership is not null)
        {
            return activeMembership.TeamId;
        }

        var teams = await _client.From<TeamRow>().Get();
        return teams.Models.FirstOrDefault()?.Id;
    }

    public async Task<IReadOnlyList<TrainingCardViewModel>> LoadUpcomingAsync(
        Guid teamId, Guid currentUserId, PastRdvVisibilityPreference pastVisibility)
    {
        var now = DateTime.UtcNow;
        if (_upcomingCache is { } cached
            && IsCacheHit(cached.TeamId, cached.UserId, cached.PastVisibility, cached.CachedAt, teamId, currentUserId, pastVisibility, now))
        {
            return cached.Cards;
        }

        var nowParis = TimeZoneInfo.ConvertTimeFromUtc(now, ParisTimeZone);
        var horizonEndDate = nowParis.Date.AddDays(HorizonDays);

        var slots = (await _client.From<RecurringSlotRow>().Where(s => s.TeamId == teamId).Get()).Models;
        var cancellations = (await _client.From<TrainingCancellationRow>().Where(c => c.TeamId == teamId).Get()).Models;
        var trainings = (await _client.From<TrainingRow>().Where(t => t.TeamId == teamId).Get()).Models
            .Select(FixTimestamps)
            .ToList();

        var occurrences = ComputeOccurrences(slots, cancellations, trainings, nowParis, horizonEndDate, pastVisibility)
            .OrderBy(o => o.StartsAt)
            .ToList();

        // Roster présent/absent/sans réponse : Joueurs uniquement
        // (Entraîneur/Admin exclus, ils ne s'auto-déclarent jamais — voir NotAPlayerException).
        var memberships = (await _client.From<MembershipRow>().Where(m => m.TeamId == teamId).Get()).Models;
        var activePlayerUserIds = memberships
            .Where(m => m.Role == "player" && m.EndDate is null)
            .Select(m => m.UserId)
            .Distinct()
            .ToList();

        // Table entière plutôt qu'un filtre IN (...) : club ~30 personnes, plus simple à lire,
        // et déjà lisible par tout authentifié (policy user_select_authenticated).
        var users = (await _client.From<UserRow>().Get()).Models;
        var displayNameByUserId = users.ToDictionary(u => u.Id, u => u.DisplayName);

        var cards = new List<TrainingCardViewModel>();
        foreach (var occurrence in occurrences)
        {
            var responsesByUserId = new Dictionary<Guid, string>();
            if (occurrence.Materialized is { } materialized)
            {
                var responses = await _client.From<ResponseRow>().Where(r => r.TrainingId == materialized.Id).Get();
                foreach (var response in responses.Models)
                {
                    // UserId non-null : n'agit que sur des occurrences à venir, jamais anonymisées
                    // (issue #117, réservé aux Saisons passées).
                    responsesByUserId[response.UserId!.Value] = response.Value;
                }
            }

            var present = new List<string>();
            var absent = new List<string>();
            var unknown = new List<string>();
            foreach (var userId in activePlayerUserIds)
            {
                var name = displayNameByUserId.GetValueOrDefault(userId, "?");
                if (!responsesByUserId.TryGetValue(userId, out var value))
                {
                    unknown.Add(name);
                }
                else if (value == "present")
                {
                    present.Add(name);
                }
                else
                {
                    absent.Add(name);
                }
            }

            var cancelled = occurrence.Materialized?.Cancelled ?? false;
            var cancellationReason = cancelled
                ? ResolveCancellationReason(
                    cancellations, TimeZoneInfo.ConvertTimeFromUtc(occurrence.StartsAt, ParisTimeZone).Date)
                : null;

            cards.Add(new TrainingCardViewModel(
                occurrence.Materialized?.Id,
                occurrence.StartsAt,
                occurrence.EndsAt,
                cancelled,
                RdvVisibility.IsPast(occurrence.EndsAt, now),
                occurrence.Materialized?.Source,
                present,
                absent,
                unknown,
                responsesByUserId.GetValueOrDefault(currentUserId),
                cancellationReason));
        }

        _upcomingCache = (teamId, currentUserId, pastVisibility, now, cards);
        return cards;
    }

    /// <summary>
    /// Répond Présent/Absent pour l'Utilisateur courant (self uniquement, #20).
    /// Réservé au Rôle Joueur (voir <see cref="NotAPlayerException"/>) ; refusé une fois
    /// l'Entraînement « Terminé » (voir <see cref="RdvFinishedException"/>, issue #138) ;
    /// matérialise l'Entraînement d'abord si l'occurrence est encore virtuelle (spec §4 étape 2).
    /// </summary>
    public async Task RespondAsync(Guid teamId, TrainingCardViewModel occurrence, Guid currentUserId, string value)
    {
        if (!await IsActivePlayerAsync(teamId, currentUserId))
        {
            var team = await _client.From<TeamRow>().Where(t => t.Id == teamId).Single();
            throw new NotAPlayerException(team?.Name ?? "?");
        }

        if (RdvVisibility.IsPast(occurrence.EndsAt, DateTime.UtcNow))
        {
            throw new RdvFinishedException();
        }

        var trainingId = occurrence.TrainingId
            ?? (await MaterializeAsync(teamId, occurrence.StartsAt, occurrence.EndsAt)).Id;

        var existing = await _client.From<ResponseRow>()
            .Where(r => r.UserId == currentUserId && r.TrainingId == trainingId)
            .Single();

        if (existing is null)
        {
            await _client.From<ResponseRow>().Insert(new ResponseRow
            {
                UserId = currentUserId,
                TrainingId = trainingId,
                Value = value,
            });
        }
        else
        {
            existing.Value = value;
            await _client.From<ResponseRow>().Where(r => r.Id == existing.Id).Update(existing);
        }

        _upcomingCache = null;
    }

    /// <summary>
    /// Crée un Rdv manuel (Entraîneur/Admin, issue #27, source=manual) — RLS
    /// (<c>training_insert_member_or_coach</c>) revalide déjà le Rôle côté serveur.
    /// </summary>
    public async Task CreateManualAsync(Guid teamId, DateTime startsAt, DateTime endsAt)
    {
        await _client.From<TrainingRow>().Insert(BuildManualTraining(teamId, startsAt, endsAt));
        _upcomingCache = null;
    }

    /// <summary>Ligne `training` par id, pour préremplir le formulaire de modification (issue #27).</summary>
    public async Task<TrainingRow?> LoadTrainingAsync(Guid trainingId)
    {
        var training = await _client.From<TrainingRow>().Where(t => t.Id == trainingId).Single();
        return training is null ? null : FixTimestamps(training);
    }

    /// <summary>
    /// Modifie les horaires d'un Entraînement déjà créé, manuel ou non (Entraîneur/Admin, issue
    /// #27/#85) — RLS (<c>training_update_coach</c>) revalide déjà le Rôle côté serveur, sans
    /// distinction de source.
    /// </summary>
    public async Task UpdateManualAsync(Guid trainingId, DateTime startsAt, DateTime endsAt)
    {
        var training = await _client.From<TrainingRow>().Where(t => t.Id == trainingId).Single()
            ?? throw new InvalidOperationException($"Entraînement {trainingId} introuvable.");

        var updated = ApplyManualUpdate(FixTimestamps(training), startsAt, endsAt);
        await _client.From<TrainingRow>().Where(t => t.Id == trainingId).Update(updated);
        _upcomingCache = null;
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

        if (training.Source != "manual")
        {
            throw new InvalidOperationException("Seul un Entraînement manuel peut être supprimé.");
        }

        await _client.From<TrainingRow>().Where(t => t.Id == trainingId).Delete();
        _upcomingCache = null;
    }

    /// <summary>
    /// Annule sa propre Réponse — supprime la ligne (spec CONTEXT.md, pas de statut "annulé").
    /// Refusé une fois l'Entraînement « Terminé » (<see cref="RdvFinishedException"/>, issue #138).
    /// </summary>
    public async Task CancelResponseAsync(Guid trainingId, DateTime endsAt, Guid currentUserId)
    {
        if (RdvVisibility.IsPast(endsAt, DateTime.UtcNow))
        {
            throw new RdvFinishedException();
        }

        await _client.From<ResponseRow>().Where(r => r.UserId == currentUserId && r.TrainingId == trainingId).Delete();
        _upcomingCache = null;
    }

    /// <summary>
    /// L'Utilisateur courant peut-il créer une annulation sur cette Équipe (spec §3.3 : Entraîneur/Admin) ?
    /// Gate seulement l'affichage du formulaire — RLS reste le seul point d'application réel (spec §3.3).
    /// </summary>
    public async Task<bool> IsCoachOrAdminAsync(Guid teamId, Guid userId)
    {
        var user = await _client.From<UserRow>().Where(u => u.Id == userId).Single();
        if (user?.IsAdmin == true)
        {
            return true;
        }

        var memberships = await _client.From<MembershipRow>().Where(m => m.UserId == userId && m.TeamId == teamId).Get();
        return memberships.Models.Any(m => m.Role == "coach" && m.EndDate is null);
    }

    /// <summary>
    /// L'Utilisateur courant a-t-il une Adhésion Joueur active sur cette Équipe ?
    /// Même garde que <see cref="RespondAsync"/>, exposée ici pour piloter l'affichage des boutons Présent/Absent :
    /// un Entraîneur/Admin qui n'est pas aussi Joueur ne doit pas les voir.
    /// </summary>
    public async Task<bool> IsActivePlayerAsync(Guid teamId, Guid userId)
    {
        var memberships = await _client.From<MembershipRow>().Where(m => m.UserId == userId && m.TeamId == teamId).Get();
        return memberships.Models.Any(m => m.Role == "player" && m.EndDate is null);
    }

    /// <summary>
    /// Annulation ponctuelle ou de période (spec §4 étape 3) : insère la plage, marque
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

        var trainings = (await _client.From<TrainingRow>().Where(t => t.TeamId == teamId).Get()).Models
            .Select(FixTimestamps)
            .ToList();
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

        _upcomingCache = null;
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

        _upcomingCache = null;
    }

    /// <summary>
    /// Construit la ligne `training` d'un Rdv manuel (Entraîneur/Admin, issue #27, source=manual).
    /// Pure — testée directement en unitaire.
    /// </summary>
    internal static TrainingRow BuildManualTraining(Guid teamId, DateTime startsAt, DateTime endsAt)
    {
        ValidateManualTimes(startsAt, endsAt);

        return new TrainingRow
        {
            TeamId = teamId,
            StartsAt = startsAt,
            EndsAt = endsAt,
            Source = "manual",
            Cancelled = false,
        };
    }

    /// <summary>
    /// Modifie les horaires d'un Entraînement déjà créé (Entraîneur/Admin) — disponible pour tout
    /// Entraînement, manuel ou auto-généré (issue #85 : "Modifier" toujours visible), en le faisant
    /// basculer en source=manual : une fois corrigée, la ligne n'est plus jamais écrasée par une
    /// régénération automatique (spec §3.2). Pure — testée directement en unitaire.
    /// </summary>
    internal static TrainingRow ApplyManualUpdate(TrainingRow training, DateTime startsAt, DateTime endsAt)
    {
        ValidateManualTimes(startsAt, endsAt);

        training.StartsAt = startsAt;
        training.EndsAt = endsAt;
        training.Source = "manual";
        return training;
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
                Source = "auto_slot",
                Cancelled = cancelled,
            });
            return FixTimestamps(inserted.Models.Single());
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

            return FixTimestamps(existing);
        }
    }

    /// <summary>
    /// Le cache de <see cref="LoadUpcomingAsync"/> couvre-t-il la même Équipe/Utilisateur/préférence
    /// de masquage des Rdv passés, et n'a-t-il pas dépassé <see cref="CacheTtl"/> ?
    /// Pure — testée directement en unitaire.
    /// </summary>
    internal static bool IsCacheHit(
        Guid cachedTeamId, Guid cachedUserId, PastRdvVisibilityPreference cachedPastVisibility, DateTime cachedAt,
        Guid teamId, Guid currentUserId, PastRdvVisibilityPreference pastVisibility, DateTime now) =>
        cachedTeamId == teamId && cachedUserId == currentUserId && cachedPastVisibility == pastVisibility
        && now - cachedAt < CacheTtl;

    /// <summary>
    /// Corrige StartsAt/EndsAt d'un Entraînement fraîchement lu depuis Supabase —
    /// voir <see cref="PostgrestDateTimeExtensions.FixPostgrestTimestamptz"/>.
    /// </summary>
    private static TrainingRow FixTimestamps(TrainingRow training)
    {
        training.StartsAt = training.StartsAt.FixPostgrestTimestamptz();
        training.EndsAt = training.EndsAt.FixPostgrestTimestamptz();
        return training;
    }

    /// <summary>
    /// Calcule les occurrences virtuelles depuis les Créneaux récurrents, en excluant les plages
    /// annulées sans ligne déjà matérialisée, et les fusionne avec les Entraînements matérialisés
    /// de la fenêtre (spec §4 étapes 1 et 3). Pure — testée directement en unitaire.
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
                var startsAtUtc = ParisToUtc(startsAtParis);
                var endsAtUtc = ParisToUtc(endsAtParis);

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

            var startsAtParis = TimeZoneInfo.ConvertTimeFromUtc(training.StartsAt, ParisTimeZone);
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

                result.Add((ParisToUtc(date + slot.StartTime), ParisToUtc(date + slot.EndTime)));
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

    private static DateTime ParisToUtc(DateTime parisLocal) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(parisLocal, DateTimeKind.Unspecified), ParisTimeZone);

    /// <summary>
    /// Sélectionne, parmi les Entraînements déjà matérialisés, ceux qui tombent dans une plage
    /// d'annulation et ne sont pas déjà cancelled=true (spec §4 étape 3). Pure — testée directement en unitaire.
    /// </summary>
    internal static List<TrainingRow> TrainingsToCancel(
        IReadOnlyList<TrainingRow> trainings, DateTime startDate, DateTime endDate)
    {
        return trainings
            .Where(t => !t.Cancelled)
            .Where(t =>
            {
                var startsAtDateParis = TimeZoneInfo.ConvertTimeFromUtc(t.StartsAt, ParisTimeZone).Date;
                return startsAtDateParis >= startDate.Date && startsAtDateParis <= endDate.Date;
            })
            .ToList();
    }
}

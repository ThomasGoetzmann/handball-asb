using HandballAsb.Web.Auth;
using HandballAsb.Web.Caching;
using HandballAsb.Web.Models;
using Microsoft.Extensions.Logging;
using Supabase.Postgrest;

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
    private readonly PermissionChecker _permissionChecker;
    private readonly ReferenceDataCache _referenceCache;
    private readonly ReferenceDataService _referenceData;
    private readonly ILogger<TrainingService> _logger;

    // TrainingService est Scoped, donc une seule instance pour toute la session (pas de scope par
    // requête en Blazor WebAssembly) : ce cache survit à la navigation entre Entraînement et Match,
    // et évite de tout recharger à chaque fois. Invalidé par les méthodes qui écrivent ci-dessous,
    // et par sa propre expiration (CacheTtl) : sinon la Réponse d'un coéquipier resterait invisible
    // tant qu'on ne déclenche pas soi-même une écriture.
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(30);
    // Une entrée par Équipe (issue #159, "Tous" charge N Équipes dans le même cycle de rendu) :
    // un seul slot partagé ferait s'évincer les Équipes entre elles à chaque rendu de la vue
    // combinée, annulant tout bénéfice du cache dès qu'un Utilisateur a plus d'une Équipe.
    private readonly Dictionary<Guid, (Guid UserId, PastRdvVisibilityPreference PastVisibility, DateTime CachedAt, IReadOnlyList<TrainingCardViewModel> Cards)> _upcomingCache = new();

    public TrainingService(
        Supabase.Client client, PermissionChecker permissionChecker, ReferenceDataCache referenceCache,
        ReferenceDataService referenceData, ILogger<TrainingService> logger)
    {
        _client = client;
        _permissionChecker = permissionChecker;
        _referenceCache = referenceCache;
        _referenceData = referenceData;
        _logger = logger;
    }

    /// <summary>
    /// Équipes VISIBLES de l'Utilisateur pour le sélecteur d'Équipe (issue #159, remplace l'ex-
    /// "équipe courante" globale de <c>ResolveCurrentTeamIdAsync</c>) : Adhésion active (IsPlayer/
    /// IsCoachOrAdmin, recalculés PAR Équipe via <c>has_permission</c>, jamais dupliqué côté C#) ou
    /// bypass <c>voir_statistiques</c> (Admin/Responsable, #159). Filtré ici en C#, pas en RLS :
    /// depuis <c>team_select_authenticated</c> (issue #190, Calendrier), la RLS de <c>team</c> est
    /// ouverte à tout Utilisateur authentifié — sans ce filtre, un Entraîneur verrait toutes les
    /// Équipes du Club dans ce sélecteur, pas seulement la sienne (régression constatée, #191).
    /// </summary>
    public Task<IReadOnlyList<TrainingTeamOption>> LoadTeamOptionsAsync(Guid userId) =>
        _referenceCache.GetOrAddAsync($"team-options:{userId}", TimeSpan.FromSeconds(60), async () =>
        {
            // Visibilité et Rôles calculés côté base en un seul appel (RPC get_my_team_options),
            // plutôt que 3 RPC has_permission par Équipe : même règles, triées par nom.
            var rows = await _client.Rpc<List<TeamOptionRpcRow>>("get_my_team_options", null) ?? [];
            return (IReadOnlyList<TrainingTeamOption>)rows.Select(r => r.ToTeamOption()).ToList();
        });

    /// <summary>
    /// L'Utilisateur courant est-il Entraîneur/Admin sur AU MOINS UNE Équipe (existentiel, p_team_id
    /// omis côté has_permission) ? Sert uniquement à décider si les entrées "Équipe"/"Statistiques"/
    /// "Annuler des Entraînements" du menu ⚙ (AppLayout, globales, hors contexte d'une Équipe
    /// précise) doivent être proposées — jamais utilisé pour autoriser une action concrète, qui
    /// reste toujours vérifiée par Équipe (<see cref="IsCoachOrAdminAsync"/>).
    /// </summary>
    public Task<bool> IsCoachOrAdminOnAnyTeamAsync(Guid userId) =>
        _permissionChecker.HasPermissionAsync(userId, "gerer_rdv");

    /// <summary>
    /// L'Utilisateur a-t-il au moins une Équipe (Adhésion active, ou bypass <c>voir_statistiques</c>
    /// pour un Rôle global Admin/Responsable) ? Gate global d'AppLayout (issue #159) et redirection
    /// par défaut de "/" (issue #191) — existentiel et bon marché (2 appels max), contrairement à
    /// <see cref="LoadTeamOptionsAsync"/> qui recalcule la visibilité PAR Équipe (coût proportionnel
    /// au nombre d'Équipes du Club) pour construire les options du sélecteur.
    /// </summary>
    public async Task<bool> HasAnyTeamAsync(Guid userId)
    {
        if (await _permissionChecker.HasPermissionAsync(userId, "voir_statistiques"))
        {
            return true;
        }

        var memberships = await _client.From<MembershipRow>().Where(m => m.UserId == userId && m.EndDate == null).Get();
        return memberships.Models.Count > 0;
    }

    public async Task<IReadOnlyList<TrainingCardViewModel>> LoadUpcomingAsync(
        Guid teamId, Guid currentUserId, PastRdvVisibilityPreference pastVisibility)
    {
        var now = DateTime.UtcNow;
        if (_upcomingCache.TryGetValue(teamId, out var cached)
            && IsCacheHit(teamId, cached.UserId, cached.PastVisibility, cached.CachedAt, teamId, currentUserId, pastVisibility, now))
        {
            return cached.Cards;
        }

        var nowParis = TimeZoneInfo.ConvertTimeFromUtc(now, ParisTimeZone);
        var horizonEndDate = nowParis.Date.AddDays(HorizonDays);

        // Requêtes indépendantes : en parallèle plutôt qu'awaited en série.
        var slotsTask = _client.From<RecurringSlotRow>().Where(s => s.TeamId == teamId).Get();
        var cancellationsTask = _client.From<TrainingCancellationRow>().Where(c => c.TeamId == teamId).Get();
        var trainingsTask = _client.From<TrainingRow>().Where(t => t.TeamId == teamId).Get();
        var playerRoleTask = _referenceData.LoadRoleAsync("player");
        var membershipsTask = _client.From<MembershipRow>().Where(m => m.TeamId == teamId).Get();
        var usersTask = _referenceData.LoadUsersAsync();
        await Task.WhenAll(slotsTask, cancellationsTask, trainingsTask, playerRoleTask, membershipsTask, usersTask);

        var slots = slotsTask.Result.Models;
        var cancellations = cancellationsTask.Result.Models;
        var trainings = trainingsTask.Result.Models
            .Select(FixTimestamps)
            .ToList();

        var occurrences = ComputeOccurrences(slots, cancellations, trainings, nowParis, horizonEndDate, pastVisibility)
            .OrderBy(o => o.StartsAt)
            .ToList();

        // Roster présent/absent/sans réponse : Joueurs uniquement
        // (Entraîneur/Admin exclus, ils ne s'auto-déclarent jamais — voir NotAPlayerException).
        var activePlayerUserIds = membershipsTask.Result.Models
            .Where(m => m.RoleId == playerRoleTask.Result.Id && m.EndDate is null)
            .Select(m => m.UserId)
            .Distinct()
            .ToList();

        var displayNameByUserId = usersTask.Result.ToDictionary(u => u.Id, u => u.DisplayName);

        // Une seule requête batchée par IDs d'Entraînement matérialisé plutôt qu'une par occurrence.
        var responsesByTraining = GroupResponsesByTraining(
            await LoadResponsesAsync(occurrences.Where(o => o.Materialized is not null).Select(o => o.Materialized!.Id).ToList()));

        var cards = new List<TrainingCardViewModel>();
        foreach (var occurrence in occurrences)
        {
            var responsesByUserId = occurrence.Materialized is { } materialized
                ? responsesByTraining.GetValueOrDefault(materialized.Id) ?? []
                : new Dictionary<Guid, string>();
            var roster = BuildRoster(activePlayerUserIds, displayNameByUserId, responsesByUserId);

            var cancelled = occurrence.Materialized?.Cancelled ?? false;
            var cancellationReason = cancelled
                ? ResolveCancellationReason(
                    cancellations, TimeZoneInfo.ConvertTimeFromUtc(occurrence.StartsAt, ParisTimeZone).Date)
                : null;

            cards.Add(new TrainingCardViewModel(
                teamId,
                occurrence.Materialized?.Id,
                occurrence.StartsAt,
                occurrence.EndsAt,
                cancelled,
                RdvVisibility.IsPast(occurrence.EndsAt, now),
                occurrence.Materialized?.Source,
                roster.Present,
                roster.Absent,
                roster.Unknown,
                responsesByUserId.GetValueOrDefault(currentUserId),
                cancellationReason));
        }

        _upcomingCache[teamId] = (currentUserId, pastVisibility, now, cards);
        return cards;
    }

    /// <summary>
    /// Répartition des Joueurs actifs d'une Équipe entre Présent/Absent/Sans réponse pour un
    /// Entraînement donné, chaque liste triée par ordre alphabétique pour l'affichage (issue tri
    /// alphabétique). Pure — testée directement en unitaire.
    /// </summary>
    internal static TrainingRoster BuildRoster(
        IReadOnlyList<Guid> activePlayerUserIds,
        IReadOnlyDictionary<Guid, string> displayNameByUserId,
        IReadOnlyDictionary<Guid, string> responsesByUserId)
    {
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

        return new TrainingRoster(
            present.OrderBy(name => name, StringComparer.Ordinal).ToList(),
            absent.OrderBy(name => name, StringComparer.Ordinal).ToList(),
            unknown.OrderBy(name => name, StringComparer.Ordinal).ToList());
    }

    internal readonly record struct TrainingRoster(
        IReadOnlyList<string> Present, IReadOnlyList<string> Absent, IReadOnlyList<string> Unknown);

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

        _upcomingCache.Clear();
    }

    /// <summary>
    /// Crée un Rdv manuel (Entraîneur/Admin, issue #27, source=manual) — RLS
    /// (<c>training_insert_member_or_coach</c>) revalide déjà le Rôle côté serveur.
    /// </summary>
    public async Task CreateManualAsync(Guid teamId, DateTime startsAt, DateTime endsAt)
    {
        await _client.From<TrainingRow>().Insert(BuildManualTraining(teamId, startsAt, endsAt));
        _upcomingCache.Clear();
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
        _upcomingCache.Clear();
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
        _upcomingCache.Clear();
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
        _upcomingCache.Clear();
    }

    /// <summary>
    /// L'Utilisateur courant peut-il gérer les Rdv de cette Équipe (gerer_rdv, spec §3.3 :
    /// Entraîneur/Admin) ? Gate seulement l'affichage du formulaire — RLS reste le seul point
    /// d'application réel (spec §3.3).
    /// </summary>
    public Task<bool> IsCoachOrAdminAsync(Guid teamId, Guid userId) =>
        _permissionChecker.HasPermissionAsync(userId, "gerer_rdv", teamId);

    /// <summary>
    /// L'Utilisateur courant a-t-il la permission renseigner_presence (Rôle Joueur uniquement) sur
    /// cette Équipe ? Même garde que <see cref="RespondAsync"/>, exposée ici pour piloter
    /// l'affichage des boutons Présent/Absent : un Entraîneur/Admin qui n'est pas aussi Joueur ne
    /// doit pas les voir.
    /// </summary>
    public Task<bool> IsActivePlayerAsync(Guid teamId, Guid userId) =>
        _permissionChecker.HasPermissionAsync(userId, "renseigner_presence", teamId);

    /// <summary>
    /// Équipe cible du bouton "+ Créer un Entraînement" (issue #159) : jamais de repli implicite
    /// sur une Équipe non choisie explicitement dès qu'il y a ambiguïté — soit une seule Équipe
    /// coachable existe (aucun choix à faire), soit une Équipe précise est déjà sélectionnée via
    /// les chips ; sinon (Tous + plusieurs Équipes coachables) le bouton reste caché, voir
    /// Trainings.razor. Pure — testée directement en unitaire.
    /// </summary>
    internal static Guid? ResolveCreateTargetTeamId(IReadOnlyList<TrainingTeamOption> teams, Guid? selectedTeamId)
    {
        if (selectedTeamId is { } id)
        {
            return teams.FirstOrDefault(t => t.TeamId == id) is { IsCoachOrAdmin: true } selected ? selected.TeamId : null;
        }

        var coachableTeams = teams.Where(t => t.IsCoachOrAdmin).ToList();
        return coachableTeams.Count == 1 ? coachableTeams[0].TeamId : null;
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

        _upcomingCache.Clear();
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

        _upcomingCache.Clear();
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

    private async Task<List<ResponseRow>> LoadResponsesAsync(IReadOnlyList<Guid> trainingIds)
    {
        if (trainingIds.Count == 0)
        {
            return [];
        }

        var responses = await _client.From<ResponseRow>()
            .Filter(r => r.TrainingId!, Constants.Operator.In, trainingIds.ToList())
            .Get();
        return responses.Models;
    }

    /// <summary>
    /// Regroupe les Réponses par Entraînement puis par Utilisateur (une requête batchée plutôt
    /// qu'une par Entraînement, voir <see cref="LoadUpcomingAsync"/>). Pure — testée directement en unitaire.
    /// </summary>
    internal static Dictionary<Guid, Dictionary<Guid, string>> GroupResponsesByTraining(
        IReadOnlyList<ResponseRow> responses)
    {
        var byTraining = new Dictionary<Guid, Dictionary<Guid, string>>();
        foreach (var response in responses)
        {
            var trainingId = response.TrainingId!.Value;
            if (!byTraining.TryGetValue(trainingId, out var byUser))
            {
                byUser = [];
                byTraining[trainingId] = byUser;
            }

            // UserId non-null : n'agit que sur des occurrences à venir, jamais anonymisées
            // (issue #117, réservé aux Saisons passées).
            byUser[response.UserId!.Value] = response.Value;
        }

        return byTraining;
    }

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

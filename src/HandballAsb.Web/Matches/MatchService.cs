using System.Globalization;
using HandballAsb.Web.Auth;
using HandballAsb.Web.Models;
using HandballAsb.Web.Trainings;
using Microsoft.Extensions.Logging;
using Supabase.Postgrest;

namespace HandballAsb.Web.Matches;

/// <summary>
/// Écran Match (spec §7.1, issue #22) : charge les Matchs déjà en base (seed manuel en v1, scraper
/// à venir #23) dans l'horizon choisi par l'Utilisateur (Préférences ⚙, #28), agrège les Réponses,
/// et gère les Réponses elles-mêmes (self uniquement, comme #20). Contrairement à l'Entraînement,
/// aucune occurrence virtuelle à calculer : un Match est toujours une ligne réelle,
/// éventuellement sans date encore fixée (pas encore un Rdv).
/// </summary>
public sealed class MatchService
{
    private readonly Supabase.Client _client;
    private readonly PermissionChecker _permissionChecker;
    private readonly ILogger<MatchService> _logger;

    // MatchService est Scoped, donc une seule instance pour toute la session (pas de scope par
    // requête en Blazor WebAssembly) : ce cache survit à la navigation entre Match et Entraînement,
    // et évite de tout recharger à chaque fois. Invalidé par les méthodes qui écrivent ci-dessous,
    // et par sa propre expiration (CacheTtl) : sinon la Réponse d'un coéquipier resterait invisible
    // tant qu'on ne déclenche pas soi-même une écriture.
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(30);
    // Une entrée par Équipe (issue #160, "Tous" charge N Équipes dans le même cycle de rendu — même
    // raison que TrainingService.LoadUpcomingAsync, #159) : un seul slot partagé ferait s'évincer les
    // Équipes entre elles à chaque rendu de la vue combinée par Compétition.
    private readonly Dictionary<Guid, (Guid UserId, MatchDisplayHorizon Horizon, PastRdvVisibilityPreference PastVisibility, DateTime CachedAt, IReadOnlyList<MatchCardViewModel> Cards)> _upcomingCache = new();

    public MatchService(Supabase.Client client, PermissionChecker permissionChecker, ILogger<MatchService> logger)
    {
        _client = client;
        _permissionChecker = permissionChecker;
        _logger = logger;
    }

    /// <summary>
    /// L'Utilisateur courant peut-il gérer la Sélection de ce Match (gerer_selection_match) ?
    /// Contrairement aux autres actions de gestion d'Équipe/Rdv, l'Admin n'a PAS cette permission
    /// (résolution #145 : décision de coaching, pas d'administration) — jamais la même chose que
    /// <see cref="Trainings.TrainingService.IsCoachOrAdminAsync"/> (gerer_rdv) depuis la migration RBAC.
    /// </summary>
    public Task<bool> CanManageSelectionAsync(Guid teamId, Guid userId) =>
        _permissionChecker.HasPermissionAsync(userId, "gerer_selection_match", teamId);

    public async Task<IReadOnlyList<MatchCardViewModel>> LoadUpcomingAsync(
        Guid teamId, Guid currentUserId, MatchDisplayHorizon horizon, PastRdvVisibilityPreference pastVisibility)
    {
        var now = DateTime.UtcNow;
        if (_upcomingCache.TryGetValue(teamId, out var cached)
            && IsCacheHit(teamId, cached.UserId, cached.Horizon, cached.PastVisibility, cached.CachedAt, teamId, currentUserId, horizon, pastVisibility, now))
        {
            return cached.Cards;
        }

        var matches = OrderForDisplay(FilterByHorizon(
            (await _client.From<MatchRow>().Where(m => m.TeamId == teamId).Get()).Models
                .Select(FixTimestamps)
                .ToList(),
            horizon,
            pastVisibility,
            now));
        var matchIds = matches.Select(m => m.Id).ToList();

        // Ces cinq requêtes sont indépendantes une fois `matches` connu : parties en parallèle
        // plutôt qu'awaited en série (elles l'étaient avant, cf. historique).
        var competitionsTask = _client.From<CompetitionRow>().Where(c => c.TeamId == teamId).Get();
        var membershipsTask = _client.From<MembershipRow>().Where(m => m.TeamId == teamId).Get();
        // Table entière plutôt qu'un filtre IN (...) : club ~30 personnes, plus simple à lire,
        // et déjà lisible par tout authentifié (policy user_select_authenticated).
        var usersTask = _client.From<UserRow>().Get();
        var playerRoleTask = _client.From<RoleRow>().Where(r => r.Name == "player").Single();
        // Une seule requête batchée par IDs de Match plutôt qu'une par Match (ex-N+1).
        var responsesTask = LoadResponsesAsync(matchIds);
        await Task.WhenAll(competitionsTask, membershipsTask, usersTask, playerRoleTask, responsesTask);

        var competitionLabelById = competitionsTask.Result.Models.ToDictionary(c => c.Id, c => c.Label);

        // Roster présent/absent/sans réponse : Joueurs uniquement, même règle que l'Entraînement
        // (Entraîneur/Admin exclus, ils ne s'auto-déclarent jamais — voir NotAPlayerException).
        var activePlayerUserIds = membershipsTask.Result.Models
            .Where(m => m.RoleId == playerRoleTask.Result!.Id && m.EndDate is null)
            .Select(m => m.UserId)
            .Distinct()
            .ToList();

        var displayNameByUserId = usersTask.Result.Models.ToDictionary(u => u.Id, u => u.DisplayName);
        var responsesByMatch = GroupResponsesByMatch(responsesTask.Result);

        // Sélections des Réponses ci-dessus (#119) — connu seulement une fois les Réponses chargées,
        // donc après le WhenAll plutôt que parti en parallèle avec lui.
        var responseIds = responsesTask.Result.Select(r => r.Id).ToList();
        var selectedAtByResponseId = await LoadSelectedAtByResponseIdAsync(responseIds);

        var cards = new List<MatchCardViewModel>();
        foreach (var match in matches)
        {
            var responsesByUserId = responsesByMatch.GetValueOrDefault(match.Id) ?? [];
            var roster = BuildRoster(activePlayerUserIds, displayNameByUserId, responsesByUserId, selectedAtByResponseId);

            cards.Add(new MatchCardViewModel(
                match.Id,
                match.StartsAt,
                match.CompetitionId,
                competitionLabelById.GetValueOrDefault(match.CompetitionId, "?"),
                match.Opponent,
                match.IsHome,
                match.Location,
                match.LocationLat,
                match.LocationLon,
                match.EstimatedWindowStart,
                match.EstimatedWindowEnd,
                match.Source,
                match.Cancelled,
                match.StartsAt is { } startsAt && RdvVisibility.IsPast(startsAt, now),
                teamId,
                roster.Present,
                roster.Absent,
                roster.Unknown,
                responsesByUserId.TryGetValue(currentUserId, out var myResponse) ? myResponse.Value : null));
        }

        _upcomingCache[teamId] = (currentUserId, horizon, pastVisibility, now, cards);
        return cards;
    }

    /// <summary>
    /// Date de Sélection (#119) par Réponse déjà Sélectionnée, parmi celles données — une seule
    /// requête batchée plutôt qu'une par Réponse. SelectedAt sert à ordonner l'affichage de la
    /// pastille de rang sur l'écran de Sélection.
    /// </summary>
    private async Task<Dictionary<Guid, DateTime>> LoadSelectedAtByResponseIdAsync(IReadOnlyList<Guid> responseIds)
    {
        if (responseIds.Count == 0)
        {
            return [];
        }

        var selections = await _client.From<MatchSelectionRow>()
            .Filter(s => s.ResponseId, Constants.Operator.In, responseIds.ToList())
            .Get();
        return selections.Models.ToDictionary(s => s.ResponseId, s => s.SelectedAt);
    }

    /// <summary>
    /// Réponses de tous les Matchs donnés en une seule requête (`match_id IN (...)`) plutôt
    /// qu'une requête par Match.
    /// </summary>
    private async Task<List<ResponseRow>> LoadResponsesAsync(IReadOnlyList<Guid> matchIds)
    {
        if (matchIds.Count == 0)
        {
            return [];
        }

        var responses = await _client.From<ResponseRow>()
            .Filter(r => r.MatchId!, Constants.Operator.In, matchIds.ToList())
            .Get();
        return responses.Models;
    }

    // Lieu par défaut d'un Match manuel laissé vide (issue #85) — même adresse que les Matchs à
    // domicile déjà seedés (migration seed_matches).
    private const string DefaultLocation = "Complexe sportif, Rue des Sports, 67660 Betschdorf";

    /// <summary>
    /// Construit la ligne `match` d'un Rdv manuel (Entraîneur/Admin, issue #27, source=manual).
    /// StartsAt/IsHome restent nuls tant que le Match n'est pas encore daté (CONTEXT.md, cas
    /// majoritaire en début de saison) ; Location retombe sur <see cref="DefaultLocation"/> si
    /// laissé vide. Pure — testée directement en unitaire.
    /// </summary>
    internal static MatchRow BuildManualMatch(
        Guid teamId, Guid competitionId, string opponent, bool? isHome, DateTime? startsAt, string? location)
    {
        return new MatchRow
        {
            TeamId = teamId,
            CompetitionId = competitionId,
            Opponent = ValidateOpponent(opponent),
            IsHome = isHome,
            StartsAt = startsAt,
            Location = NormalizeLocation(location),
            Source = "manual",
        };
    }

    /// <summary>
    /// Modifie les informations d'un Match déjà créé (Entraîneur/Admin) — disponible pour tout
    /// Match, manuel ou scrapé (issue #85 : "Modifier" toujours visible), en le faisant basculer en
    /// source=manual : une fois corrigée, la ligne n'est plus jamais écrasée par un re-scrape (spec
    /// §3.2). Pure — testée directement en unitaire.
    /// </summary>
    internal static MatchRow ApplyManualUpdate(
        MatchRow match, Guid competitionId, string opponent, bool? isHome, DateTime? startsAt, string? location)
    {
        match.CompetitionId = competitionId;
        match.Opponent = ValidateOpponent(opponent);
        match.IsHome = isHome;
        match.StartsAt = startsAt;
        match.Location = NormalizeLocation(location);
        match.Source = "manual";
        return match;
    }

    private static string ValidateOpponent(string opponent)
    {
        var trimmed = opponent.Trim();
        if (trimmed.Length == 0)
        {
            throw new ArgumentException("Le nom de l'adversaire ne peut pas être vide.", nameof(opponent));
        }

        return trimmed;
    }

    private static string NormalizeLocation(string? location) =>
        string.IsNullOrWhiteSpace(location) ? DefaultLocation : location.Trim();

    /// <summary>
    /// Crée un Rdv manuel (Entraîneur/Admin, issue #27, source=manual) — RLS (<c>match_insert_coach</c>)
    /// revalide déjà le Rôle côté serveur.
    /// </summary>
    public async Task CreateManualAsync(
        Guid teamId, Guid competitionId, string opponent, bool? isHome, DateTime? startsAt, string? location)
    {
        await _client.From<MatchRow>().Insert(BuildManualMatch(teamId, competitionId, opponent, isHome, startsAt, location));
        _upcomingCache.Clear();
    }

    /// <summary>Ligne `match` par id, pour préremplir le formulaire de modification (issue #27).</summary>
    public async Task<MatchRow?> LoadMatchAsync(Guid matchId)
    {
        var match = await _client.From<MatchRow>().Where(m => m.Id == matchId).Single();
        return match is null ? null : FixTimestamps(match);
    }

    /// <summary>
    /// Modifie les informations d'un Match déjà créé, manuel ou non (Entraîneur/Admin, issue
    /// #27/#85) — RLS (<c>match_update_coach</c>) revalide déjà le Rôle côté serveur, sans
    /// distinction de source.
    /// </summary>
    public async Task UpdateManualAsync(
        Guid matchId, Guid competitionId, string opponent, bool? isHome, DateTime? startsAt, string? location)
    {
        var match = await _client.From<MatchRow>().Where(m => m.Id == matchId).Single()
            ?? throw new InvalidOperationException($"Match {matchId} introuvable.");

        var updated = ApplyManualUpdate(FixTimestamps(match), competitionId, opponent, isHome, startsAt, location);
        await _client.From<MatchRow>().Where(m => m.Id == matchId).Update(updated);
        _upcomingCache.Clear();
    }

    /// <summary>
    /// Compétitions de l'Équipe (spec §3.1), pour le sélecteur du formulaire de création manuelle
    /// de Match (issue #27).
    /// </summary>
    public async Task<IReadOnlyList<CompetitionRow>> LoadCompetitionsAsync(Guid teamId) =>
        (await _client.From<CompetitionRow>().Where(c => c.TeamId == teamId).Get()).Models;

    /// <summary>
    /// Compétitions du filtre de l'écran Match (issue #160, chips Variante B actée sur #147), à
    /// travers toutes les Équipes visibles de l'Utilisateur (<see cref="TrainingService.LoadTeamOptionsAsync"/>,
    /// même résolution de Rôle par Adhésion que l'Entraînement, #159) — triées par libellé.
    /// </summary>
    public async Task<IReadOnlyList<MatchCompetitionOption>> LoadCompetitionOptionsAsync(
        IReadOnlyList<TrainingTeamOption> teamOptions)
    {
        var options = new List<MatchCompetitionOption>();
        foreach (var team in teamOptions)
        {
            var competitions = await LoadCompetitionsAsync(team.TeamId);
            options.AddRange(competitions.Select(c => new MatchCompetitionOption(c.Id, team.TeamId, c.Label)));
        }

        return options.OrderBy(c => c.Label, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// Équipe cible du bouton "+ Créer un Match" (issue #160) : contrairement à l'Entraînement
    /// (<see cref="TrainingService.ResolveCreateTargetTeamId"/>, Équipe choisie directement), le
    /// filtre de l'écran Match porte sur la Compétition — son Équipe se déduit directement (une
    /// Compétition appartient toujours à exactement une Équipe, CONTEXT.md), donc jamais ambiguë une
    /// fois une Compétition précise choisie. Sans Compétition choisie ("Tous"), même repli que
    /// l'Entraînement : jamais implicite dès qu'il y a plus d'une Équipe coachable. Pure — testée
    /// directement en unitaire.
    /// </summary>
    internal static Guid? ResolveCreateTargetTeamId(
        IReadOnlyList<TrainingTeamOption> teams, IReadOnlyList<MatchCompetitionOption> competitions, Guid? selectedCompetitionId)
    {
        if (selectedCompetitionId is not { } competitionId)
        {
            return TrainingService.ResolveCreateTargetTeamId(teams, selectedTeamId: null);
        }

        var competition = competitions.FirstOrDefault(c => c.CompetitionId == competitionId);
        if (competition is null)
        {
            return null;
        }

        return teams.FirstOrDefault(t => t.TeamId == competition.TeamId) is { IsCoachOrAdmin: true } team ? team.TeamId : null;
    }

    /// <summary>
    /// Répond Présent/Absent pour l'Utilisateur courant (self uniquement, comme #20).
    /// Réservé au Rôle Joueur (voir <see cref="NotAPlayerException"/>) ; refusé une fois le Match
    /// « Terminé » (<see cref="RdvFinishedException"/>, issue #138) ; un Match n'a jamais besoin
    /// d'être matérialisé au préalable, contrairement à l'Entraînement — la ligne existe déjà.
    /// </summary>
    public async Task RespondAsync(Guid teamId, Guid matchId, DateTime? startsAt, Guid currentUserId, string value)
    {
        if (!await IsActivePlayerAsync(teamId, currentUserId))
        {
            var team = await _client.From<TeamRow>().Where(t => t.Id == teamId).Single();
            throw new NotAPlayerException(team?.Name ?? "?");
        }

        if (startsAt is { } s && RdvVisibility.IsPast(s, DateTime.UtcNow))
        {
            throw new RdvFinishedException();
        }

        var existing = await _client.From<ResponseRow>()
            .Where(r => r.UserId == currentUserId && r.MatchId == matchId)
            .Single();

        if (existing is null)
        {
            await _client.From<ResponseRow>().Insert(new ResponseRow
            {
                UserId = currentUserId,
                MatchId = matchId,
                Value = value,
            });
        }
        else
        {
            existing.Value = value;
            await _client.From<ResponseRow>().Where(r => r.Id == existing.Id).Update(existing);

            // Réponse → Absent : la Sélection éventuelle disparaît avec elle (#89), par code
            // applicatif — la ligne `response` n'est pas supprimée ici, contrairement au cas
            // Sans réponse (CancelResponseAsync) où le FK ON DELETE CASCADE suffit.
            if (value == "absent")
            {
                await _client.From<MatchSelectionRow>().Where(s => s.ResponseId == existing.Id).Delete();
            }
        }

        _upcomingCache.Clear();
    }

    /// <summary>
    /// Présents au Match donné, avec leur état de Sélection (#118/#119) — indépendant du cache de
    /// <see cref="LoadUpcomingAsync"/> (doit fonctionner même pour un Match passé, hors de l'horizon
    /// affiché sur l'écran Match).
    /// </summary>
    public async Task<IReadOnlyList<PresentPlayer>> LoadPresentPlayersAsync(Guid matchId, Guid teamId)
    {
        var membershipsTask = _client.From<MembershipRow>().Where(m => m.TeamId == teamId).Get();
        var usersTask = _client.From<UserRow>().Get();
        var playerRoleTask = _client.From<RoleRow>().Where(r => r.Name == "player").Single();
        var responsesTask = _client.From<ResponseRow>().Where(r => r.MatchId == matchId).Get();
        await Task.WhenAll(membershipsTask, usersTask, playerRoleTask, responsesTask);

        var activePlayerUserIds = membershipsTask.Result.Models
            .Where(m => m.RoleId == playerRoleTask.Result!.Id && m.EndDate is null)
            .Select(m => m.UserId)
            .ToHashSet();
        var displayNameByUserId = usersTask.Result.Models.ToDictionary(u => u.Id, u => u.DisplayName);
        var presentResponses = responsesTask.Result.Models
            .Where(r => r.Value == "present" && activePlayerUserIds.Contains(r.UserId!.Value))
            .ToList();

        var selectedAtByResponseId = await LoadSelectedAtByResponseIdAsync(presentResponses.Select(r => r.Id).ToList());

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
    /// Tri par ordre alphabétique des Présents pour l'affichage (issue tri alphabétique) — utilisé
    /// par l'écran de Sélection (<see cref="LoadPresentPlayersAsync"/>). Le rang de Sélection
    /// (badge, voir MatchSelection.razor) reste basé sur <c>SelectedAt</c>, indépendant de cet
    /// ordre d'affichage. Pure — testée directement en unitaire.
    /// </summary>
    internal static List<PresentPlayer> SortPresentPlayersByName(List<PresentPlayer> players) =>
        players.OrderBy(p => p.Name, StringComparer.Ordinal).ToList();

    /// <summary>
    /// Double sélection (CONTEXT.md, issue #170) pour l'écran de Sélection : pour chaque Présent,
    /// les autres Matchs de la même Équipe (Compétition différente) où il est déjà Sélectionné le
    /// même weekend que <paramref name="currentMatch"/>. Indépendant du cache de
    /// <see cref="LoadUpcomingAsync"/>, comme <see cref="LoadPresentPlayersAsync"/>.
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<DoubleSelectionConflict>>> LoadDoubleSelectionConflictsAsync(MatchRow currentMatch)
    {
        if (currentMatch.StartsAt is null)
        {
            return new Dictionary<Guid, IReadOnlyList<DoubleSelectionConflict>>();
        }

        var otherMatches = (await _client.From<MatchRow>().Where(m => m.TeamId == currentMatch.TeamId).Get()).Models
            .Select(FixTimestamps)
            .Where(m => m.Id != currentMatch.Id)
            .ToList();

        var competitionsTask = _client.From<CompetitionRow>().Where(c => c.TeamId == currentMatch.TeamId).Get();
        var responsesTask = LoadResponsesAsync(otherMatches.Select(m => m.Id).ToList());
        await Task.WhenAll(competitionsTask, responsesTask);

        var competitionLabelById = competitionsTask.Result.Models.ToDictionary(c => c.Id, c => c.Label);
        var presentResponses = responsesTask.Result.Where(r => r.Value == "present").ToList();

        var selections = presentResponses.Count == 0
            ? []
            : (await _client.From<MatchSelectionRow>()
                .Filter(s => s.ResponseId, Constants.Operator.In, presentResponses.Select(r => r.Id).ToList())
                .Get()).Models;
        var selectedResponseIds = selections.Select(s => s.ResponseId).ToHashSet();

        var selectedUserIdsByMatchId = presentResponses
            .Where(r => selectedResponseIds.Contains(r.Id))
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

        _upcomingCache.Clear();
    }

    /// <summary>
    /// Annule un Match, quel que soit son <c>source</c> (Entraîneur/Admin, issue #27) — pose
    /// cancelled=true sans jamais supprimer la ligne, les Réponses déjà données restent
    /// conservées. Contrairement à l'Entraînement, un Match est toujours une ligne réelle : pas de
    /// plage ni d'occurrence virtuelle à gérer, juste ce basculement direct.
    /// </summary>
    public async Task CancelAsync(Guid matchId)
    {
        var match = await _client.From<MatchRow>().Where(m => m.Id == matchId).Single()
            ?? throw new InvalidOperationException($"Match {matchId} introuvable.");

        match.Cancelled = true;
        await _client.From<MatchRow>().Where(m => m.Id == matchId).Update(match);
        _upcomingCache.Clear();
    }

    /// <summary>Rétablit un Match annulé (retour arrière depuis la carte, Entraîneur/Admin).</summary>
    public async Task RestoreAsync(Guid matchId)
    {
        var match = await _client.From<MatchRow>().Where(m => m.Id == matchId).Single()
            ?? throw new InvalidOperationException($"Match {matchId} introuvable.");

        match.Cancelled = false;
        await _client.From<MatchRow>().Where(m => m.Id == matchId).Update(match);
        _upcomingCache.Clear();
    }

    /// <summary>
    /// Supprime réellement un Match manuel (Entraîneur/Admin, issue #27) — contrairement à
    /// l'Annulation (cancelled=true), retire complètement la ligne ; réservé aux lignes
    /// source=manual, RLS (<c>match_delete_coach_manual</c>) revalide déjà Rôle et source côté
    /// serveur. Les Réponses déjà données disparaissent avec (ON DELETE CASCADE, même migration).
    /// </summary>
    public async Task DeleteManualAsync(Guid matchId)
    {
        var match = await _client.From<MatchRow>().Where(m => m.Id == matchId).Single()
            ?? throw new InvalidOperationException($"Match {matchId} introuvable.");

        if (match.Source != "manual")
        {
            throw new InvalidOperationException("Seul un Match manuel peut être supprimé.");
        }

        await _client.From<MatchRow>().Where(m => m.Id == matchId).Delete();
        _upcomingCache.Clear();
    }

    /// <summary>
    /// Annule sa propre Réponse — supprime la ligne (spec CONTEXT.md, pas de statut "annulé").
    /// Refusé une fois le Match « Terminé » (<see cref="RdvFinishedException"/>, issue #138).
    /// </summary>
    public async Task CancelResponseAsync(Guid matchId, DateTime? startsAt, Guid currentUserId)
    {
        if (startsAt is { } s && RdvVisibility.IsPast(s, DateTime.UtcNow))
        {
            throw new RdvFinishedException();
        }

        await _client.From<ResponseRow>().Where(r => r.UserId == currentUserId && r.MatchId == matchId).Delete();
        _upcomingCache.Clear();
    }

    // Duplique volontairement TrainingService.IsActivePlayerAsync (même permission, même règle) :
    // les deux écrans n'ont pas d'autre dépendance commune, et l'AppShell calcule déjà IsPlayer
    // une fois pour l'affichage — cette méthode ne sert qu'à revalider côté service avant écriture.
    private Task<bool> IsActivePlayerAsync(Guid teamId, Guid userId) =>
        _permissionChecker.HasPermissionAsync(userId, "renseigner_presence", teamId);

    /// <summary>
    /// Le cache de <see cref="LoadUpcomingAsync"/> couvre-t-il la même Équipe/Utilisateur/Horizon/
    /// préférence de masquage des Rdv passés, et n'a-t-il pas dépassé <see cref="CacheTtl"/> ?
    /// Pure — testée directement en unitaire.
    /// </summary>
    internal static bool IsCacheHit(
        Guid cachedTeamId, Guid cachedUserId, MatchDisplayHorizon cachedHorizon, PastRdvVisibilityPreference cachedPastVisibility, DateTime cachedAt,
        Guid teamId, Guid currentUserId, MatchDisplayHorizon horizon, PastRdvVisibilityPreference pastVisibility, DateTime now) =>
        cachedTeamId == teamId && cachedUserId == currentUserId && cachedHorizon == horizon
        && cachedPastVisibility == pastVisibility && now - cachedAt < CacheTtl;

    /// <summary>
    /// Corrige StartsAt d'un Match fraîchement lu depuis Supabase, quand elle est renseignée —
    /// voir <see cref="PostgrestDateTimeExtensions.FixPostgrestTimestamptz"/>.
    /// </summary>
    private static MatchRow FixTimestamps(MatchRow match)
    {
        if (match.StartsAt is { } startsAt)
        {
            match.StartsAt = startsAt.FixPostgrestTimestamptz();
        }

        return match;
    }

    /// <summary>
    /// Tri unifié par <c>starts_at ?? estimated_window_start</c> (Journée, CONTEXT.md, issue #158) :
    /// un Match FFHB pas encore daté se positionne à sa place naturelle grâce à la fenêtre estimée de
    /// sa Journée, comparable entre Compétitions parallèles d'une même Équipe (ex. SM1/SM2) — plus de
    /// section "Date à confirmer" séparée. Un Match sans aucune des deux (Tournoi, ou Rdv manuel
    /// jamais daté) reste à la fin. Pure — testée directement en unitaire.
    /// </summary>
    internal static List<MatchRow> OrderForDisplay(IReadOnlyList<MatchRow> matches) =>
        matches
            .OrderBy(m => EffectiveSortDate(m.StartsAt, m.EstimatedWindowStart) is null)
            .ThenBy(m => EffectiveSortDate(m.StartsAt, m.EstimatedWindowStart))
            .ThenBy(m => m.Opponent, StringComparer.Ordinal)
            .ToList();

    /// <summary>
    /// Même tri que l'overload <see cref="OrderForDisplay(IReadOnlyList{MatchRow})"/>, appliqué à la
    /// vue combinée multi-Équipe (issue #160, "Tous" fusionne les cartes de plusieurs Équipes déjà
    /// triées par <see cref="LoadUpcomingAsync"/> individuellement — il reste à re-trier l'union).
    /// Pure — testée directement en unitaire.
    /// </summary>
    internal static List<MatchCardViewModel> OrderForDisplay(IReadOnlyList<MatchCardViewModel> matches) =>
        matches
            .OrderBy(m => EffectiveSortDate(m.StartsAt, m.EstimatedWindowStart) is null)
            .ThenBy(m => EffectiveSortDate(m.StartsAt, m.EstimatedWindowStart))
            .ThenBy(m => m.Opponent, StringComparer.Ordinal)
            .ToList();

    /// <summary>
    /// Date effective d'un Match pour le tri/l'horizon (issue #158) : la date réelle si connue,
    /// sinon la fenêtre estimée de sa Journée (nulle pour un Match manuel/Tournoi). Ne sert jamais au
    /// masquage "Rdv passés", qui reste basé uniquement sur la date réelle.
    /// </summary>
    private static DateTime? EffectiveSortDate(DateTime? startsAt, DateTime? estimatedWindowStart) =>
        startsAt ?? estimatedWindowStart;

    /// <summary>
    /// Réponse résumée pour l'affichage carte Match : la valeur (spec CONTEXT.md) et l'id de la
    /// ligne `response`, nécessaire pour retrouver sa Sélection éventuelle (`match_selection.response_id`, #119).
    /// </summary>
    internal readonly record struct ResponseSummary(Guid ResponseId, string Value);

    /// <summary>
    /// Regroupe les Réponses par Match puis par Utilisateur (une requête batchée plutôt qu'une
    /// par Match, voir <see cref="LoadUpcomingAsync"/>). Pure — testée directement en unitaire.
    /// </summary>
    internal static Dictionary<Guid, Dictionary<Guid, ResponseSummary>> GroupResponsesByMatch(
        IReadOnlyList<ResponseRow> responses)
    {
        var byMatch = new Dictionary<Guid, Dictionary<Guid, ResponseSummary>>();
        foreach (var response in responses)
        {
            var matchId = response.MatchId!.Value;
            if (!byMatch.TryGetValue(matchId, out var byUser))
            {
                byUser = [];
                byMatch[matchId] = byUser;
            }

            // UserId non-null : n'agit que sur des Matchs à venir (LoadUpcomingAsync), jamais
            // anonymisés (issue #117, réservé aux Saisons passées).
            byUser[response.UserId!.Value] = new ResponseSummary(response.Id, response.Value);
        }

        return byMatch;
    }

    internal readonly record struct Roster(
        IReadOnlyList<PresentPlayer> Present, IReadOnlyList<string> Absent, IReadOnlyList<string> Unknown);

    /// <summary>
    /// Répartition des Joueurs actifs d'une Équipe entre Présent/Absent/Sans réponse pour un Match
    /// donné, chaque liste triée par ordre alphabétique pour l'affichage (issue tri alphabétique) —
    /// y compris la scission Sélectionnés/non-sélectionnés de <see cref="Components.Matches.MatchCard"/>,
    /// qui filtre <see cref="Roster.Present"/> déjà trié. Pure — testée directement en unitaire.
    /// </summary>
    internal static Roster BuildRoster(
        IReadOnlyList<Guid> activePlayerUserIds,
        IReadOnlyDictionary<Guid, string> displayNameByUserId,
        IReadOnlyDictionary<Guid, ResponseSummary> responsesByUserId,
        IReadOnlyDictionary<Guid, DateTime> selectedAtByResponseId)
    {
        var present = new List<PresentPlayer>();
        var absent = new List<string>();
        var unknown = new List<string>();
        foreach (var userId in activePlayerUserIds)
        {
            var name = displayNameByUserId.GetValueOrDefault(userId, "?");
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

    /// <summary>
    /// Écran de Sélection (#118) accessible : Match daté et non annulé — sinon redirection vers
    /// <c>/matchs</c>. Le Rôle Entraîneur/Admin est vérifié à part (<see cref="TrainingService.IsCoachOrAdminAsync"/>),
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
    /// Deux Matchs tombent-ils sur le même weekend (CONTEXT.md § Double sélection) : vendredi,
    /// samedi et dimanche d'une même semaine civile, jour entier, à l'heure de Paris comme
    /// <see cref="FilterByHorizon"/>. Pure — testée directement en unitaire.
    /// </summary>
    internal static bool IsSameWeekend(DateTime a, DateTime b)
    {
        var anchorA = WeekendAnchor(TimeZoneInfo.ConvertTimeFromUtc(a, TrainingService.ParisTimeZone).Date);
        var anchorB = WeekendAnchor(TimeZoneInfo.ConvertTimeFromUtc(b, TrainingService.ParisTimeZone).Date);
        return anchorA is not null && anchorA == anchorB;
    }

    /// <summary>
    /// Date du samedi d'ancrage du weekend contenant cette date — vendredi/samedi/dimanche
    /// seulement, un Match en semaine (lundi-jeudi) n'appartient à aucun weekend.
    /// </summary>
    private static DateTime? WeekendAnchor(DateTime date) => date.DayOfWeek switch
    {
        DayOfWeek.Friday => date.AddDays(1),
        DayOfWeek.Saturday => date,
        DayOfWeek.Sunday => date.AddDays(-1),
        _ => null,
    };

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
            && IsSameWeekend(m.StartsAt.Value, currentMatch.StartsAt!.Value));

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
        var culture = CultureInfo.GetCultureInfo("fr-FR");
        var dayName = culture.TextInfo.ToTitleCase(startsAtParis.ToString("dddd", culture));
        var monthName = culture.TextInfo.ToTitleCase(startsAtParis.ToString("MMMM", culture));

        var lines = new List<string>
        {
            $"Sélection – Match vs {opponent ?? "Adversaire à confirmer"}",
            $"{dayName} {startsAtParis.Day} {monthName}, {startsAtParis:HH}h{startsAtParis:mm}",
        };
        if (location is not null)
        {
            lines.Add(location);
        }

        lines.Add("");
        lines.AddRange(selectedNames.Select((name, index) => $"{index + 1}. {name}"));

        return string.Join('\n', lines);
    }

    /// <summary>
    /// Ne garde que les Matchs dans l'horizon choisi (Préférences ⚙, spec §7.1), et exclut le Match
    /// passé selon la préférence « Cacher les rdv passés » (issue #137, ex-issue #116) via
    /// <see cref="RdvVisibility.IsHidden"/>, partagée avec l'Entraînement (issue #136) — borne basse
    /// continue, indépendante de l'horizon et de toute notion de Saison, et basée uniquement sur la
    /// date réelle (<see cref="MatchRow.StartsAt"/>) : la fenêtre estimée d'un Match pas encore daté
    /// n'a aucun effet sur ce masquage (critère d'acceptation explicite, issue #158). La borne haute
    /// (horizon), en revanche, compte la fenêtre estimée via <see cref="EffectiveSortDate"/> : un
    /// Match FFHB pas encore daté peut donc sortir de l'horizon si sa Journée est trop lointaine. Un
    /// Match sans aucune des deux (Tournoi, Rdv manuel jamais daté) reste toujours affiché. La date
    /// calendaire du Match est convertie à l'heure de Paris (comme son affichage,
    /// <see cref="Components.Matches.MatchCard.FormatDate"/>) avant comparaison.
    /// Pure — testée directement en unitaire.
    /// </summary>
    internal static List<MatchRow> FilterByHorizon(
        IReadOnlyList<MatchRow> matches, MatchDisplayHorizon horizon, PastRdvVisibilityPreference pastVisibility, DateTime now)
    {
        // switch exhaustif plutôt qu'un ternaire : une valeur d'enum ajoutée plus tard sans être
        // traitée ici doit planter fort, pas retomber silencieusement sur un autre horizon.
        DateTime? cutoff = horizon switch
        {
            MatchDisplayHorizon.OneMonth => now.AddMonths(1),
            MatchDisplayHorizon.ThreeMonths => now.AddMonths(3),
            MatchDisplayHorizon.WholeSeason => null,
            _ => throw new ArgumentOutOfRangeException(nameof(horizon), horizon, "Horizon inconnu."),
        };

        var todayParis = TimeZoneInfo.ConvertTimeFromUtc(now, TrainingService.ParisTimeZone).Date;

        return matches
            .Where(m => m.StartsAt is null || !RdvVisibility.IsHidden(
                TimeZoneInfo.ConvertTimeFromUtc(m.StartsAt.Value, TrainingService.ParisTimeZone).Date, todayParis, pastVisibility))
            .Where(m => EffectiveSortDate(m.StartsAt, m.EstimatedWindowStart) is null || cutoff is null
                || EffectiveSortDate(m.StartsAt, m.EstimatedWindowStart) <= cutoff)
            .ToList();
    }
}

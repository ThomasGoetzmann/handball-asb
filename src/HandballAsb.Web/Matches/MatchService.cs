using HandballAsb.Web.Auth;
using HandballAsb.Web.Caching;
using HandballAsb.Web.Models;
using HandballAsb.Web.Rdv;
using HandballAsb.Web.Trainings;

namespace HandballAsb.Web.Matches;

/// <summary>
/// Écran Match (issues #6 et #22) : charge les Matchs déjà en base (seed manuel en v1, scraper
/// à venir #23) dans l'horizon choisi par l'Utilisateur (Préférences ⚙, #28), agrège les Réponses,
/// et gère les Réponses elles-mêmes (self uniquement, comme #20). Contrairement à l'Entraînement,
/// aucune occurrence virtuelle à calculer : un Match est toujours une ligne réelle,
/// éventuellement sans date encore fixée (pas encore un Rdv).
/// </summary>
public sealed class MatchService
{
    private readonly Supabase.Client _client;
    private readonly ReferenceDataService _referenceData;
    private readonly RdvResponses _responses;
    private readonly IRdvResponseStore _store;
    private readonly RdvListCache<MatchCardViewModel> _listCache;
    private readonly ILogger<MatchService> _logger;
    private readonly TimeProvider _time;

    public MatchService(
        Supabase.Client client, ReferenceDataService referenceData,
        RdvResponses responses, IRdvResponseStore store, RdvListCache<MatchCardViewModel> listCache, ILogger<MatchService> logger,
        TimeProvider time)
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
    /// Matchs de l'écran Match : ceux de la Compétition choisie, ou de toutes les Équipes visibles
    /// pour « Tous » (issue #160), triés ensemble par <see cref="OrderForDisplay(IReadOnlyList{MatchCardViewModel})"/>.
    /// </summary>
    public async Task<IReadOnlyList<MatchCardViewModel>> LoadForSelectionAsync(
        IReadOnlyList<TeamOption> teamOptions, IReadOnlyList<MatchCompetitionOption> competitionOptions,
        Guid? selectedCompetitionId, Guid currentUserId, MatchDisplayHorizon horizon, PastRdvVisibilityPreference pastVisibility)
    {
        // Une Équipe par chargement, en parallèle.
        var cardsByTeam = await Task.WhenAll(
            TeamIdsToLoad(teamOptions, competitionOptions, selectedCompetitionId)
                .Select(teamId => LoadUpcomingAsync(teamId, currentUserId, horizon, pastVisibility)));
        var cards = cardsByTeam.SelectMany(c => c).ToList();

        if (selectedCompetitionId is { } competitionId)
        {
            cards = cards.Where(c => c.CompetitionId == competitionId).ToList();
        }

        return OrderForDisplay(cards);
    }

    /// <summary>
    /// Équipes à charger : une Compétition précise choisie ne requiert que son Équipe (même
    /// optimisation que <see cref="TrainingService.ResolveCreateTargetTeamId"/> côté « Tous » : jamais
    /// besoin de tout recharger dès que le choix désambiguïse l'Équipe) ; « Tous » charge chaque
    /// Équipe visible et fusionne (#159). Pure — testée directement en unitaire.
    /// </summary>
    internal static IReadOnlyList<Guid> TeamIdsToLoad(
        IReadOnlyList<TeamOption> teamOptions, IReadOnlyList<MatchCompetitionOption> competitionOptions, Guid? selectedCompetitionId)
    {
        if (selectedCompetitionId is { } competitionId
            && competitionOptions.FirstOrDefault(c => c.CompetitionId == competitionId) is { } competition)
        {
            return [competition.TeamId];
        }

        return teamOptions.Select(t => t.TeamId).ToList();
    }

    /// <summary>
    /// « Terminé » dès le début du Match (la Réponse est alors figée, un Match n'ayant pas de fin) ;
    /// « En cours » pendant <see cref="RdvVisibility.MatchApproximateDuration"/> après ce début.
    /// </summary>
    internal static (bool Finished, bool InProgress) ComputeRdvState(DateTime? startsAt, DateTime now) =>
        startsAt is { } start
            ? (RdvVisibility.IsPast(start, now), RdvVisibility.IsMatchInProgress(start, now))
            : (false, false);

    public Task<IReadOnlyList<MatchCardViewModel>> LoadUpcomingAsync(
        Guid teamId, Guid currentUserId, MatchDisplayHorizon horizon, PastRdvVisibilityPreference pastVisibility) =>
        _listCache.GetOrLoadAsync(
            teamId, currentUserId, (horizon, pastVisibility), () => BuildUpcomingAsync(teamId, currentUserId, horizon, pastVisibility));

    private async Task<IReadOnlyList<MatchCardViewModel>> BuildUpcomingAsync(
        Guid teamId, Guid currentUserId, MatchDisplayHorizon horizon, PastRdvVisibilityPreference pastVisibility)
    {
        var now = _time.GetUtcNow().UtcDateTime;
        var matches = OrderForDisplay(FilterByHorizon(
            (await _client.From<MatchRow>().Where(m => m.TeamId == teamId).Get()).Models
                .ToList(),
            horizon,
            pastVisibility,
            now));
        var matchIds = matches.Select(m => m.Id).ToList();

        // Ces requêtes sont indépendantes une fois `matches` connu : parties en parallèle
        // plutôt qu'awaited en série (elles l'étaient avant, cf. historique).
        var competitionsTask = _referenceData.LoadCompetitionsAsync(teamId);
        // Roster présent/absent/sans réponse : Joueurs uniquement (Entraîneur/Admin exclus, ils ne
        // s'auto-déclarent jamais — voir NotAPlayerException).
        var playersTask = _store.LoadActivePlayersAsync(teamId);
        // Une seule requête batchée par IDs de Match plutôt qu'une par Match (ex-N+1).
        var responsesTask = _store.LoadResponsesAsync(RdvKind.Match, matchIds);
        await Task.WhenAll(competitionsTask, playersTask, responsesTask);

        var competitionLabelById = competitionsTask.Result.ToDictionary(c => c.Id, c => c.Label);
        var responsesByMatch = RdvRoster.GroupByRdv(responsesTask.Result, r => r.MatchId!.Value);

        // Sélections des Réponses ci-dessus (#119) — connu seulement une fois les Réponses chargées,
        // donc après le WhenAll plutôt que parti en parallèle avec lui.
        var responseIds = responsesTask.Result.Select(r => r.Id).ToList();
        var selectedAtByResponseId = await _store.LoadSelectedAtByResponseIdAsync(responseIds);

        var cards = new List<MatchCardViewModel>();
        foreach (var match in matches)
        {
            var responsesByUserId = responsesByMatch.GetValueOrDefault(match.Id) ?? [];
            var roster = RdvRoster.Build(playersTask.Result, responsesByUserId, selectedAtByResponseId);

            cards.Add(ToCard(
                match,
                competitionLabelById.GetValueOrDefault(match.CompetitionId, "?"),
                teamId,
                roster,
                responsesByUserId.TryGetValue(currentUserId, out var myResponse) ? myResponse.Value : null,
                now));
        }

        return cards;
    }

    /// <summary>Carte d'une ligne Match, avec son roster et la Réponse de l'Utilisateur courant.</summary>
    internal static MatchCardViewModel ToCard(
        MatchRow match, string competitionLabel, Guid teamId, Roster roster, string? myResponse, DateTime now)
    {
        var rdvState = ComputeRdvState(match.StartsAt, now);
        return new MatchCardViewModel(
            match.Id,
            match.StartsAt,
            match.CompetitionId,
            competitionLabel,
            match.Opponent,
            match.IsHome,
            match.Location,
            match.LocationLat,
            match.LocationLon,
            match.EstimatedWindowStart,
            match.EstimatedWindowEnd,
            match.Source,
            match.Cancelled,
            rdvState.Finished,
            rdvState.InProgress,
            teamId,
            roster.Present,
            roster.Absent,
            roster.Unknown,
            myResponse);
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
            Source = MatchSource.Manual,
        };
    }

    /// <summary>
    /// Modifie les informations d'un Match déjà créé (Entraîneur/Admin) — disponible pour tout
    /// Match, manuel ou scrapé (issue #85 : "Modifier" toujours visible). Un Match scrapé devient un
    /// Match FFHB modifié (source=ffhb_modified_manually, issue #207) : plus jamais écrasé par un
    /// re-scrape, sans pour autant devenir supprimable. Pure — testée directement en unitaire.
    /// </summary>
    internal static MatchRow ApplyManualUpdate(
        MatchRow match, Guid competitionId, string opponent, bool? isHome, DateTime? startsAt, string? location)
    {
        match.CompetitionId = competitionId;
        match.Opponent = ValidateOpponent(opponent);
        match.IsHome = isHome;
        match.StartsAt = startsAt;

        // Les coordonnées GPS du scraper ne correspondent plus à un lieu modifié.
        var newLocation = NormalizeLocation(location);
        if (newLocation != match.Location)
        {
            match.LocationLat = null;
            match.LocationLon = null;
        }

        match.Location = newLocation;
        match.Source = MatchSource.AfterManualUpdate(match.Source);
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
        await _listCache.WriteAsync(() => _client.From<MatchRow>().Insert(BuildManualMatch(teamId, competitionId, opponent, isHome, startsAt, location)));
    }

    /// <summary>Ligne `match` par id, pour préremplir le formulaire de modification (issue #27).</summary>
    public async Task<MatchRow?> LoadMatchAsync(Guid matchId)
    {
        var match = await _client.From<MatchRow>().Where(m => m.Id == matchId).Single();
        return match;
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

        var updated = ApplyManualUpdate(match, competitionId, opponent, isHome, startsAt, location);
        await _listCache.WriteAsync(() => _client.From<MatchRow>().Where(m => m.Id == matchId).Update(updated));
    }

    /// <summary>
    /// Compétitions de l'Équipe (issue #7), pour le sélecteur du formulaire de création manuelle
    /// de Match (issue #27).
    /// </summary>
    public Task<IReadOnlyList<CompetitionRow>> LoadCompetitionsAsync(Guid teamId) =>
        _referenceData.LoadCompetitionsAsync(teamId);

    /// <summary>
    /// Compétitions du filtre de l'écran Match (issue #160, chips Variante B actée sur #147), à
    /// travers toutes les Équipes visibles de l'Utilisateur (<see cref="Access.LoadTeamOptionsAsync"/>,
    /// même résolution de Rôle par Adhésion que l'Entraînement, #159) — triées par libellé.
    /// </summary>
    public async Task<IReadOnlyList<MatchCompetitionOption>> LoadCompetitionOptionsAsync(
        IReadOnlyList<TeamOption> teamOptions)
    {
        // En parallèle : une requête (en cache) par Équipe, indépendantes entre elles.
        var competitionsByTeam = await Task.WhenAll(teamOptions.Select(async team =>
            (await LoadCompetitionsAsync(team.TeamId)).Select(c => new MatchCompetitionOption(c.Id, team.TeamId, c.Label))));
        var options = competitionsByTeam.SelectMany(o => o).ToList();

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
        IReadOnlyList<TeamOption> teams, IReadOnlyList<MatchCompetitionOption> competitions, Guid? selectedCompetitionId)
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
        await _listCache.WriteAsync(() => _responses.RespondAsync(RdvKind.Match, teamId, currentUserId, value, startsAt, () => Task.FromResult(matchId)));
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
        await _listCache.WriteAsync(() => _client.From<MatchRow>().Where(m => m.Id == matchId).Update(match));
    }

    /// <summary>Rétablit un Match annulé (retour arrière depuis la carte, Entraîneur/Admin).</summary>
    public async Task RestoreAsync(Guid matchId)
    {
        var match = await _client.From<MatchRow>().Where(m => m.Id == matchId).Single()
            ?? throw new InvalidOperationException($"Match {matchId} introuvable.");

        match.Cancelled = false;
        await _listCache.WriteAsync(() => _client.From<MatchRow>().Where(m => m.Id == matchId).Update(match));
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

        if (!MatchSource.IsCreatedManually(match.Source))
        {
            throw new InvalidOperationException("Seul un Match manuel peut être supprimé.");
        }

        await _listCache.WriteAsync(() => _client.From<MatchRow>().Where(m => m.Id == matchId).Delete());
    }

    /// <summary>
    /// Annule sa propre Réponse — supprime la ligne (spec CONTEXT.md, pas de statut "annulé").
    /// Refusé une fois le Match « Terminé » (<see cref="RdvFinishedException"/>, issue #138).
    /// </summary>
    public async Task CancelResponseAsync(Guid matchId, DateTime? startsAt, Guid currentUserId)
    {
        await _listCache.WriteAsync(() => _responses.CancelResponseAsync(RdvKind.Match, matchId, startsAt, currentUserId));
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
    /// Ne garde que les Matchs dans l'horizon choisi (Préférences ⚙, issue #6), et exclut le Match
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

        var todayParis = ParisCalendar.DateOf(now);

        return matches
            .Where(m => m.StartsAt is null || !RdvVisibility.IsHidden(
                ParisCalendar.DateOf(m.StartsAt.Value), todayParis, pastVisibility))
            .Where(m => EffectiveSortDate(m.StartsAt, m.EstimatedWindowStart) is null || cutoff is null
                || EffectiveSortDate(m.StartsAt, m.EstimatedWindowStart) <= cutoff)
            .ToList();
    }
}

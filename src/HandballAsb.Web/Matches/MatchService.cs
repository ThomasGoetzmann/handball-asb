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
    private readonly ILogger<MatchService> _logger;

    // MatchService est Scoped, donc une seule instance pour toute la session (pas de scope par
    // requête en Blazor WebAssembly) : ce cache survit à la navigation entre Match et Entraînement,
    // et évite de tout recharger à chaque fois. Invalidé par les méthodes qui écrivent ci-dessous,
    // et par sa propre expiration (CacheTtl) : sinon la Réponse d'un coéquipier resterait invisible
    // tant qu'on ne déclenche pas soi-même une écriture.
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(30);
    private (Guid TeamId, Guid UserId, MatchDisplayHorizon Horizon, DateTime CachedAt, IReadOnlyList<MatchCardViewModel> Cards)? _upcomingCache;

    public MatchService(Supabase.Client client, ILogger<MatchService> logger)
    {
        _client = client;
        _logger = logger;
    }

    public async Task<IReadOnlyList<MatchCardViewModel>> LoadUpcomingAsync(
        Guid teamId, Guid currentUserId, MatchDisplayHorizon horizon)
    {
        if (_upcomingCache is { } cached
            && IsCacheHit(cached.TeamId, cached.UserId, cached.Horizon, cached.CachedAt, teamId, currentUserId, horizon, DateTime.UtcNow))
        {
            return cached.Cards;
        }

        var matches = OrderForDisplay(FilterByHorizon(
            (await _client.From<MatchRow>().Where(m => m.TeamId == teamId).Get()).Models
                .Select(FixTimestamps)
                .ToList(),
            horizon,
            DateTime.UtcNow));
        var matchIds = matches.Select(m => m.Id).ToList();

        // Ces quatre requêtes sont indépendantes une fois `matches` connu : parties en parallèle
        // plutôt qu'awaited en série (elles l'étaient avant, cf. historique).
        var competitionsTask = _client.From<CompetitionRow>().Where(c => c.TeamId == teamId).Get();
        var membershipsTask = _client.From<MembershipRow>().Where(m => m.TeamId == teamId).Get();
        // Table entière plutôt qu'un filtre IN (...) : club ~30 personnes, plus simple à lire,
        // et déjà lisible par tout authentifié (policy user_select_authenticated).
        var usersTask = _client.From<UserRow>().Get();
        // Une seule requête batchée par IDs de Match plutôt qu'une par Match (ex-N+1).
        var responsesTask = LoadResponsesAsync(matchIds);
        await Task.WhenAll(competitionsTask, membershipsTask, usersTask, responsesTask);

        var competitionLabelById = competitionsTask.Result.Models.ToDictionary(c => c.Id, c => c.Label);

        // Roster présent/absent/sans réponse : Joueurs uniquement, même règle que l'Entraînement
        // (Entraîneur/Admin exclus, ils ne s'auto-déclarent jamais — voir NotAPlayerException).
        var activePlayerUserIds = membershipsTask.Result.Models
            .Where(m => m.Role == "player" && m.EndDate is null)
            .Select(m => m.UserId)
            .Distinct()
            .ToList();

        var displayNameByUserId = usersTask.Result.Models.ToDictionary(u => u.Id, u => u.DisplayName);
        var responsesByMatch = GroupResponsesByMatch(responsesTask.Result);

        var cards = new List<MatchCardViewModel>();
        foreach (var match in matches)
        {
            var responsesByUserId = responsesByMatch.GetValueOrDefault(match.Id) ?? [];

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

            cards.Add(new MatchCardViewModel(
                match.Id,
                match.StartsAt,
                competitionLabelById.GetValueOrDefault(match.CompetitionId, "?"),
                match.Opponent,
                match.IsHome,
                match.Location,
                match.LocationLat,
                match.LocationLon,
                match.Source,
                match.Cancelled,
                present,
                absent,
                unknown,
                responsesByUserId.GetValueOrDefault(currentUserId)));
        }

        _upcomingCache = (teamId, currentUserId, horizon, DateTime.UtcNow, cards);
        return cards;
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
        _upcomingCache = null;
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
        _upcomingCache = null;
    }

    /// <summary>
    /// Compétitions de l'Équipe (spec §3.1), pour le sélecteur du formulaire de création manuelle
    /// de Match (issue #27).
    /// </summary>
    public async Task<IReadOnlyList<CompetitionRow>> LoadCompetitionsAsync(Guid teamId) =>
        (await _client.From<CompetitionRow>().Where(c => c.TeamId == teamId).Get()).Models;

    /// <summary>
    /// Répond Présent/Absent pour l'Utilisateur courant (self uniquement, comme #20).
    /// Réservé au Rôle Joueur (voir <see cref="NotAPlayerException"/>) ; un Match n'a jamais besoin
    /// d'être matérialisé au préalable, contrairement à l'Entraînement — la ligne existe déjà.
    /// </summary>
    public async Task RespondAsync(Guid teamId, Guid matchId, Guid currentUserId, string value)
    {
        if (!await IsActivePlayerAsync(teamId, currentUserId))
        {
            var team = await _client.From<TeamRow>().Where(t => t.Id == teamId).Single();
            throw new NotAPlayerException(team?.Name ?? "?");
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
        }

        _upcomingCache = null;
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
        _upcomingCache = null;
    }

    /// <summary>Rétablit un Match annulé (retour arrière depuis la carte, Entraîneur/Admin).</summary>
    public async Task RestoreAsync(Guid matchId)
    {
        var match = await _client.From<MatchRow>().Where(m => m.Id == matchId).Single()
            ?? throw new InvalidOperationException($"Match {matchId} introuvable.");

        match.Cancelled = false;
        await _client.From<MatchRow>().Where(m => m.Id == matchId).Update(match);
        _upcomingCache = null;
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
        _upcomingCache = null;
    }

    /// <summary>Annule sa propre Réponse — supprime la ligne (spec CONTEXT.md, pas de statut "annulé").</summary>
    public async Task CancelResponseAsync(Guid matchId, Guid currentUserId)
    {
        await _client.From<ResponseRow>().Where(r => r.UserId == currentUserId && r.MatchId == matchId).Delete();
        _upcomingCache = null;
    }

    // Duplique volontairement TrainingService.IsActivePlayerAsync (même requête, même règle) :
    // les deux écrans n'ont pas d'autre dépendance commune, et l'AppShell calcule déjà IsPlayer
    // une fois pour l'affichage — cette méthode ne sert qu'à revalider côté service avant écriture.
    private async Task<bool> IsActivePlayerAsync(Guid teamId, Guid userId)
    {
        var memberships = await _client.From<MembershipRow>().Where(m => m.UserId == userId && m.TeamId == teamId).Get();
        return memberships.Models.Any(m => m.Role == "player" && m.EndDate is null);
    }

    /// <summary>
    /// Le cache de <see cref="LoadUpcomingAsync"/> couvre-t-il la même Équipe/Utilisateur/Horizon, et
    /// n'a-t-il pas dépassé <see cref="CacheTtl"/> ? Pure — testée directement en unitaire.
    /// </summary>
    internal static bool IsCacheHit(
        Guid cachedTeamId, Guid cachedUserId, MatchDisplayHorizon cachedHorizon, DateTime cachedAt,
        Guid teamId, Guid currentUserId, MatchDisplayHorizon horizon, DateTime now) =>
        cachedTeamId == teamId && cachedUserId == currentUserId && cachedHorizon == horizon && now - cachedAt < CacheTtl;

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
    /// Matchs datés triés du plus proche au plus lointain, puis Matchs sans date encore fixée à la
    /// suite (spec §7.1 : "affichés à part, sous les Matchs datés"). Pure — testée directement en
    /// unitaire.
    /// </summary>
    internal static List<MatchRow> OrderForDisplay(IReadOnlyList<MatchRow> matches) =>
        matches
            .OrderBy(m => m.StartsAt is null)
            .ThenBy(m => m.StartsAt)
            .ThenBy(m => m.Opponent, StringComparer.Ordinal)
            .ToList();

    /// <summary>
    /// Regroupe les Réponses par Match puis par Utilisateur (une requête batchée plutôt qu'une
    /// par Match, voir <see cref="LoadUpcomingAsync"/>). Pure — testée directement en unitaire.
    /// </summary>
    internal static Dictionary<Guid, Dictionary<Guid, string>> GroupResponsesByMatch(
        IReadOnlyList<ResponseRow> responses)
    {
        var byMatch = new Dictionary<Guid, Dictionary<Guid, string>>();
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
            byUser[response.UserId!.Value] = response.Value;
        }

        return byMatch;
    }

    /// <summary>
    /// Ne garde que les Matchs dans l'horizon choisi (Préférences ⚙, spec §7.1), et exclut le Match
    /// passé (issue #116) — même traitement que l'Entraînement (CONTEXT.md), borne basse continue,
    /// indépendante de l'horizon et de toute notion de Saison. Un Match sans date encore fixée reste
    /// toujours affiché : ni la borne basse ni l'horizon ne s'appliquent aux Matchs non datés.
    /// Pure — testée directement en unitaire.
    /// </summary>
    internal static List<MatchRow> FilterByHorizon(
        IReadOnlyList<MatchRow> matches, MatchDisplayHorizon horizon, DateTime now)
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

        return matches
            .Where(m => m.StartsAt is null || m.StartsAt > now)
            .Where(m => m.StartsAt is null || cutoff is null || m.StartsAt <= cutoff)
            .ToList();
    }
}

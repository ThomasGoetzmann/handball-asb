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

            byUser[response.UserId] = response.Value;
        }

        return byMatch;
    }

    /// <summary>
    /// Ne garde que les Matchs dans l'horizon choisi (Préférences ⚙, spec §7.1). Un Match sans
    /// date encore fixée reste toujours affiché : l'horizon ne s'applique qu'aux Matchs datés.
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

        return matches.Where(m => m.StartsAt is null || cutoff is null || m.StartsAt <= cutoff).ToList();
    }
}

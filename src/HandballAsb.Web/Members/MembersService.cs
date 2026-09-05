using HandballAsb.Web.Models;
using HandballAsb.Web.Profile;
using HandballAsb.Web.Users;
using Supabase.Postgrest.Exceptions;

namespace HandballAsb.Web.Members;

/// <summary>
/// Écran Gestion d'équipes (issue #75, remplace l'Invitation) : création directe d'Utilisateur (Edge Function
/// create-user), matrice Équipe × Rôle en écriture directe sur `membership`, Blocage (Edge Function
/// set-user-blocked). Visible Entraîneur/Admin ; le Blocage reste réservé à l'Admin (CONTEXT.md).
/// </summary>
public sealed class MembersService
{
    private readonly Supabase.Client _client;

    public MembersService(Supabase.Client client)
    {
        _client = client;
    }

    /// <summary>Toutes les Équipes existantes, pour construire les colonnes de la matrice.</summary>
    public async Task<IReadOnlyList<TeamRow>> LoadTeamsAsync()
    {
        var teams = await _client.From<TeamRow>().Get();
        return teams.Models;
    }

    /// <summary>Tous les `user`, pour une ligne par Utilisateur (spec #75).</summary>
    public async Task<IReadOnlyList<UserRow>> LoadAllUsersAsync()
    {
        var users = await _client.From<UserRow>().Get();
        return users.Models;
    }

    /// <summary>
    /// Corrige le nom d'affichage d'un tiers depuis l'écran Gestion d'équipes (Admin uniquement,
    /// issue #98) — même validation et même gestion de la contrainte d'unicité que le self-service
    /// de <see cref="ProfileService.UpdateDisplayNameAsync"/>, mais ciblée sur <paramref name="userId"/>
    /// plutôt que l'appelant. Aucune vérification du flag Admin ici : réservée à l'appelant (Members.razor),
    /// la policy RLS `user_update_self_or_admin` fait déjà foi côté base.
    /// </summary>
    public async Task UpdateDisplayNameAsync(Guid userId, string displayName)
    {
        var normalized = DisplayNameValidator.Normalize(displayName);

        var user = await _client.From<UserRow>().Where(u => u.Id == userId).Single()
            ?? throw new InvalidOperationException($"Utilisateur {userId} introuvable.");
        user.DisplayName = normalized;

        try
        {
            await _client.From<UserRow>().Where(u => u.Id == userId).Update(user);
        }
        // 409 Conflict : réponse Postgrest pour une violation de contrainte unique
        // (`user.display_name unique`, spec #56) — https://postgrest.org/en/stable/references/errors.html.
        catch (PostgrestException ex) when (ex.StatusCode == 409)
        {
            throw new DisplayNameAlreadyTakenException(normalized);
        }
    }

    /// <summary>
    /// Toutes les Adhésions, actives et retirées (contrairement à <c>ProfileService.LoadActiveMembershipsAsync</c>) :
    /// une Adhésion retirée doit être réouverte plutôt que dupliquée (contrainte unique
    /// user_id/team_id/role, spec #75) — voir <see cref="ResolveRoleAssignment"/>.
    /// </summary>
    public async Task<IReadOnlyList<MembershipRow>> LoadAllMembershipsAsync()
    {
        var memberships = await _client.From<MembershipRow>().Get();
        return memberships.Models;
    }

    /// <summary>Charge et assemble la matrice Utilisateur × Équipe × Rôle (<see cref="BuildMemberRows"/>) pour l'écran Gestion d'équipes.</summary>
    public async Task<IReadOnlyList<MemberRow>> LoadMemberRowsAsync(IReadOnlyList<TeamRow> teams)
    {
        var users = await LoadAllUsersAsync();
        var memberships = await LoadAllMembershipsAsync();
        return BuildMemberRows(users, memberships, teams);
    }

    /// <summary>
    /// Construit la matrice Utilisateur × Équipe × Rôle de l'écran Gestion d'équipes (spec #75) : une ligne par
    /// `user`, une paire de colonnes (Joueur/Entraîneur) par Équipe existante — cochée seulement pour
    /// une Adhésion active (end_date null). Pure — testée directement en unitaire.
    /// </summary>
    internal static List<MemberRow> BuildMemberRows(
        IReadOnlyList<UserRow> users, IReadOnlyList<MembershipRow> memberships, IReadOnlyList<TeamRow> teams)
    {
        var orderedTeams = teams.OrderBy(t => t.Name, StringComparer.Ordinal).ToList();

        return users
            .OrderBy(u => u.DisplayName, StringComparer.Ordinal)
            .Select(user =>
            {
                var activeRolesByTeam = memberships
                    .Where(m => m.UserId == user.Id && m.EndDate is null)
                    .ToLookup(m => m.TeamId, m => m.Role);

                var teamRoles = orderedTeams
                    .Select(team => new MemberTeamRoleCell(
                        team.Id,
                        team.Name,
                        activeRolesByTeam[team.Id].Contains("player"),
                        activeRolesByTeam[team.Id].Contains("coach")))
                    .ToList();

                return new MemberRow(user.Id, user.DisplayName, user.IsAdmin, user.Blocked, teamRoles);
            })
            .ToList();
    }

    /// <summary>
    /// Filtre la matrice pour l'affichage de l'écran Gestion d'équipes : un Entraîneur ne voit pas les
    /// Utilisateurs Bloqués (compte désactivé, rien à y faire sans les droits Admin) — un garde-fou
    /// utile si un Utilisateur fixture de test survit par erreur (voir MembersScreenTests). L'Admin
    /// continue de tous les voir, pour pouvoir les débloquer. Pure — testée directement en unitaire.
    /// </summary>
    internal static IReadOnlyList<MemberRow> FilterForViewer(IReadOnlyList<MemberRow> members, bool viewerIsAdmin) =>
        viewerIsAdmin ? members : members.Where(m => !m.Blocked).ToList();

    /// <summary>
    /// Détermine l'action à effectuer sur `membership` quand une case de la matrice Gestion d'équipes est
    /// cochée/décochée (spec #75) : jamais de nouvelle ligne pour un triplet user_id/team_id/role
    /// déjà existant (contrainte unique), une Adhésion retirée est réouverte plutôt que dupliquée.
    /// Pure — testée directement en unitaire.
    /// </summary>
    internal static RoleAssignmentDecision ResolveRoleAssignment(
        IReadOnlyList<MembershipRow> existingMembershipsForUser, Guid teamId, string role, bool isChecked)
    {
        var existing = existingMembershipsForUser.FirstOrDefault(m => m.TeamId == teamId && m.Role == role);

        if (isChecked)
        {
            if (existing is null)
            {
                return new RoleAssignmentDecision(RoleAssignmentAction.Insert, null);
            }

            return existing.EndDate is null
                ? new RoleAssignmentDecision(RoleAssignmentAction.NoOp, existing.Id)
                : new RoleAssignmentDecision(RoleAssignmentAction.Reopen, existing.Id);
        }

        if (existing is null || existing.EndDate is not null)
        {
            return new RoleAssignmentDecision(RoleAssignmentAction.NoOp, existing?.Id);
        }

        return new RoleAssignmentDecision(RoleAssignmentAction.Remove, existing.Id);
    }

    /// <summary>
    /// Coche/décoche un Rôle pour un Utilisateur sur une Équipe (case à cocher de la matrice
    /// Gestion d'équipes, spec #75) : insère, réouvre (end_date = null) ou retire (end_date = aujourd'hui)
    /// selon <see cref="ResolveRoleAssignment"/> — jamais de nouvelle ligne pour un même triplet
    /// user_id/team_id/role (contrainte unique).
    /// </summary>
    public async Task SetRoleAsync(Guid userId, Guid teamId, string role, bool isChecked)
    {
        var existingMemberships = (await _client.From<MembershipRow>().Where(m => m.UserId == userId).Get()).Models;
        var decision = ResolveRoleAssignment(existingMemberships, teamId, role, isChecked);

        switch (decision.Action)
        {
            case RoleAssignmentAction.Insert:
                await _client.From<MembershipRow>().Insert(
                    new MembershipRow { UserId = userId, TeamId = teamId, Role = role });
                break;

            case RoleAssignmentAction.Reopen:
            case RoleAssignmentAction.Remove:
                var membership = existingMemberships.Single(m => m.Id == decision.MembershipId);
                membership.EndDate = decision.Action == RoleAssignmentAction.Remove ? DateTime.UtcNow.Date : null;
                await _client.From<MembershipRow>().Where(m => m.Id == membership.Id).Update(membership);
                break;

            case RoleAssignmentAction.NoOp:
            default:
                break;
        }
    }

    /// <summary>
    /// Charge et assemble les Saisons éligibles pour la section Anonymisation RGPD de l'écran
    /// Membres (issue #117) — voir <see cref="BuildSeasonAnonymizationSummaries"/>.
    /// </summary>
    public async Task<IReadOnlyList<SeasonAnonymizationSummary>> LoadSeasonAnonymizationSummariesAsync()
    {
        var trainings = (await _client.From<TrainingRow>().Get()).Models;
        var matches = (await _client.From<MatchRow>().Get()).Models;
        var responses = (await _client.From<ResponseRow>().Get()).Models;
        var audits = (await _client.From<SeasonAnonymizationRow>().Get()).Models;
        var users = await LoadAllUsersAsync();

        return BuildSeasonAnonymizationSummaries(trainings, matches, responses, audits, users, DateTime.UtcNow);
    }

    /// <summary>
    /// Construit la liste des Saisons passées entièrement écoulées (jamais la Saison en cours,
    /// CONTEXT.md § Anonymisation) pour la section Anonymisation RGPD de l'écran Membres : une ligne
    /// par Saison ayant soit une Réponse encore identifiée, soit un historique d'exécution — triées
    /// de la plus récente à la plus ancienne. Pure — testée directement en unitaire.
    /// </summary>
    internal static List<SeasonAnonymizationSummary> BuildSeasonAnonymizationSummaries(
        IReadOnlyList<TrainingRow> trainings,
        IReadOnlyList<MatchRow> matches,
        IReadOnlyList<ResponseRow> responses,
        IReadOnlyList<SeasonAnonymizationRow> audits,
        IReadOnlyList<UserRow> users,
        DateTime now)
    {
        var startsAtByTrainingId = trainings.ToDictionary(t => t.Id, t => t.StartsAt);
        var startsAtByMatchId = matches
            .Where(m => m.StartsAt is not null)
            .ToDictionary(m => m.Id, m => m.StartsAt!.Value);
        var displayNameByUserId = users.ToDictionary(u => u.Id, u => u.DisplayName);

        var pendingCountBySeason = new Dictionary<DateTime, int>();
        foreach (var response in responses)
        {
            if (response.UserId is null)
            {
                continue;
            }

            // La FK training_id/match_id garantit que le Rdv référencé existe dans la liste chargée.
            var rdvStartsAt = response.TrainingId is { } trainingId
                ? startsAtByTrainingId[trainingId]
                : startsAtByMatchId[response.MatchId!.Value];

            var seasonStartDate = Season.StartDateFor(rdvStartsAt);
            if (!Season.IsFullyElapsed(seasonStartDate, now))
            {
                continue;
            }

            pendingCountBySeason[seasonStartDate] = pendingCountBySeason.GetValueOrDefault(seasonStartDate) + 1;
        }

        var lastAuditBySeason = audits
            .GroupBy(a => a.SeasonStartDate)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(a => a.PerformedAt).First());

        var seasonStartDates = pendingCountBySeason.Keys.Union(lastAuditBySeason.Keys);

        return seasonStartDates
            .OrderByDescending(s => s)
            .Select(seasonStartDate =>
            {
                var lastAudit = lastAuditBySeason.GetValueOrDefault(seasonStartDate);
                return new SeasonAnonymizationSummary(
                    seasonStartDate,
                    pendingCountBySeason.GetValueOrDefault(seasonStartDate),
                    lastAudit?.PerformedAt,
                    lastAudit is null ? null : displayNameByUserId.GetValueOrDefault(lastAudit.PerformedBy));
            })
            .ToList();
    }
}

using System.Globalization;
using System.Text;
using HandballAsb.Web.Models;
using HandballAsb.Web.Profile;
using HandballAsb.Web.Users;
using Supabase.Postgrest.Exceptions;

namespace HandballAsb.Web.Members;

/// <summary>
/// Écran Gestion d'équipes (issue #75, remplace l'Invitation) : matrice Équipe × Rôle en écriture
/// directe sur `membership`, Blocage (Edge Function set-user-blocked). La création d'Utilisateur a
/// été retirée de cet écran (issue #181) : exclusivement via le parcours Inscrire (écran Membres,
/// `/membres`) depuis la réécriture atomique de `create-user`. Visible Admin/Responsable
/// (`gerer_adhesions`, résolution #174) ; le Blocage reste réservé à `gerer_utilisateurs`.
/// </summary>
public sealed class MembersService
{
    private readonly Supabase.Client _client;

    public MembersService(Supabase.Client client)
    {
        _client = client;
    }

    /// <summary>
    /// Toutes les Équipes existantes, pour construire les colonnes de la matrice. Triées ici (même
    /// critère que <see cref="BuildMemberRows"/>) car Members.razor affiche l'en-tête depuis cette
    /// liste et les cellules depuis <see cref="MemberRow.TeamRoles"/> — les deux doivent rester dans
    /// le même ordre sous peine de décaler les colonnes (une Équipe s'affichant sous le nom d'une autre).
    /// </summary>
    public async Task<IReadOnlyList<TeamRow>> LoadTeamsAsync()
    {
        var teams = await _client.From<TeamRow>().Get();
        return teams.Models.OrderBy(t => t.Name, StringComparer.Ordinal).ToList();
    }

    /// <summary>Tous les `user`, pour une ligne par Utilisateur (spec #75).</summary>
    public async Task<IReadOnlyList<UserRow>> LoadAllUsersAsync()
    {
        var users = await _client.From<UserRow>().Get();
        return users.Models;
    }

    /// <summary>Les 5 Rôles (table `role`, issue #155/RBAC), pour résoudre `membership.role_id`.</summary>
    public async Task<IReadOnlyList<RoleRow>> LoadRolesAsync()
    {
        var roles = await _client.From<RoleRow>().Get();
        return roles.Models;
    }

    /// <summary>
    /// Les `user_id` détenant le Rôle global Admin (table `user_role`, issue #155/RBAC — remplace
    /// l'ex-colonne `user.is_admin`).
    /// </summary>
    public async Task<IReadOnlySet<Guid>> LoadAdminUserIdsAsync()
    {
        var adminRole = await _client.From<RoleRow>().Where(r => r.Name == "admin").Single();
        if (adminRole is null)
        {
            return new HashSet<Guid>();
        }

        var userRoles = await _client.From<UserRoleRow>().Where(ur => ur.RoleId == adminRole.Id).Get();
        return userRoles.Models.Select(ur => ur.UserId).ToHashSet();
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
        var roles = await LoadRolesAsync();
        var adminUserIds = await LoadAdminUserIdsAsync();
        return BuildMemberRows(users, memberships, teams, roles, adminUserIds);
    }

    /// <summary>
    /// Construit la matrice Utilisateur × Équipe × Rôle de l'écran Gestion d'équipes (spec #75) : une ligne par
    /// `user`, une paire de colonnes (Joueur/Entraîneur) par Équipe existante — cochée seulement pour
    /// une Adhésion active (end_date null). Pure — testée directement en unitaire.
    /// </summary>
    internal static List<MemberRow> BuildMemberRows(
        IReadOnlyList<UserRow> users,
        IReadOnlyList<MembershipRow> memberships,
        IReadOnlyList<TeamRow> teams,
        IReadOnlyList<RoleRow> roles,
        IReadOnlySet<Guid> adminUserIds)
    {
        var orderedTeams = teams.OrderBy(t => t.Name, StringComparer.Ordinal).ToList();
        var roleNameById = roles.ToDictionary(r => r.Id, r => r.Name);

        return users
            .OrderBy(u => u.DisplayName, StringComparer.Ordinal)
            .Select(user =>
            {
                var activeRolesByTeam = memberships
                    .Where(m => m.UserId == user.Id && m.EndDate is null)
                    .ToLookup(m => m.TeamId, m => roleNameById.GetValueOrDefault(m.RoleId));

                var teamRoles = orderedTeams
                    .Select(team => new MemberTeamRoleCell(
                        team.Id,
                        team.Name,
                        activeRolesByTeam[team.Id].Contains("player"),
                        activeRolesByTeam[team.Id].Contains("coach")))
                    .ToList();

                return new MemberRow(user.Id, user.DisplayName, adminUserIds.Contains(user.Id), user.Blocked, teamRoles);
            })
            .ToList();
    }

    /// <summary>
    /// Filtre la matrice pour l'affichage de l'écran Gestion d'équipes : un Entraîneur ne voit pas les
    /// Utilisateurs Bloqués (compte désactivé, rien à y faire sans les droits Admin) — un garde-fou
    /// utile si un Utilisateur fixture de test survit par erreur (voir MembersScreenTests). Qui peut
    /// gérer les Utilisateurs (gerer_utilisateurs) continue de tous les voir, pour pouvoir les
    /// débloquer. Pure — testée directement en unitaire.
    /// </summary>
    internal static IReadOnlyList<MemberRow> FilterForViewer(IReadOnlyList<MemberRow> members, bool canManageUsers) =>
        canManageUsers ? members : members.Where(m => !m.Blocked).ToList();

    /// <summary>
    /// Détermine l'action à effectuer sur `membership` quand une case de la matrice Gestion d'équipes est
    /// cochée/décochée (spec #75) : jamais de nouvelle ligne pour un triplet user_id/team_id/role_id
    /// déjà existant (contrainte unique), une Adhésion retirée est réouverte plutôt que dupliquée.
    /// Pure — testée directement en unitaire.
    /// </summary>
    internal static RoleAssignmentDecision ResolveRoleAssignment(
        IReadOnlyList<MembershipRow> existingMembershipsForUser, Guid teamId, Guid roleId, bool isChecked)
    {
        var existing = existingMembershipsForUser.FirstOrDefault(m => m.TeamId == teamId && m.RoleId == roleId);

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
    /// user_id/team_id/role_id (contrainte unique).
    /// </summary>
    public async Task SetRoleAsync(Guid userId, Guid teamId, Guid roleId, bool isChecked)
    {
        var existingMemberships = (await _client.From<MembershipRow>().Where(m => m.UserId == userId).Get()).Models;
        var decision = ResolveRoleAssignment(existingMemberships, teamId, roleId, isChecked);

        switch (decision.Action)
        {
            case RoleAssignmentAction.Insert:
                await _client.From<MembershipRow>().Insert(
                    new MembershipRow { UserId = userId, TeamId = teamId, RoleId = roleId });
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
    /// Détermine l'action à effectuer sur `user_role` quand une puce de Rôle global (Bénévole/
    /// Responsable) est cochée/décochée sur le parcours Inscrire ou la fiche Membre (issue #181).
    /// Contrairement à <see cref="ResolveRoleAssignment"/> (membership), pas de end_date à rouvrir :
    /// une ligne (user_id, role_id) existe ou non. Pure — testée directement en unitaire.
    /// </summary>
    internal static GlobalRoleAssignmentDecision ResolveGlobalRoleAssignment(
        IReadOnlyList<UserRoleRow> existingForUser, Guid roleId, bool isChecked)
    {
        var existing = existingForUser.FirstOrDefault(ur => ur.RoleId == roleId);

        if (isChecked)
        {
            return existing is null
                ? new GlobalRoleAssignmentDecision(GlobalRoleAssignmentAction.Insert, null)
                : new GlobalRoleAssignmentDecision(GlobalRoleAssignmentAction.NoOp, existing.Id);
        }

        return existing is null
            ? new GlobalRoleAssignmentDecision(GlobalRoleAssignmentAction.NoOp, null)
            : new GlobalRoleAssignmentDecision(GlobalRoleAssignmentAction.Delete, existing.Id);
    }

    /// <summary>
    /// Coche/décoche un Rôle global (Bénévole/Responsable, jamais Admin — policy RLS/trigger
    /// garde-fou déjà en place, issue #179) pour un Utilisateur, depuis la fiche Membre (issue #181).
    /// Écriture directe sur `user_role`, gated côté base par `gerer_roles_globaux`.
    /// </summary>
    public async Task SetGlobalRoleAsync(Guid userId, Guid roleId, bool isChecked)
    {
        var existing = (await _client.From<UserRoleRow>().Where(ur => ur.UserId == userId).Get()).Models;
        var decision = ResolveGlobalRoleAssignment(existing, roleId, isChecked);

        switch (decision.Action)
        {
            case GlobalRoleAssignmentAction.Insert:
                await _client.From<UserRoleRow>().Insert(new UserRoleRow { UserId = userId, RoleId = roleId });
                break;

            case GlobalRoleAssignmentAction.Delete:
                await _client.From<UserRoleRow>().Where(ur => ur.Id == decision.UserRoleId!.Value).Delete();
                break;

            case GlobalRoleAssignmentAction.NoOp:
            default:
                break;
        }
    }

    /// <summary>
    /// Validation groupée à la soumission du parcours Inscrire et de la fiche Membre (résolutions
    /// #175/#177, issue #181) : au moins un Rôle coché, et au moins une Équipe cochée dès que Joueur
    /// et/ou Entraîneur est coché. Bénévole/Responsable sont scopés Club (pas d'Équipe à cocher,
    /// CONTEXT.md). Email et nom affiché restent de simples champs requis, vérifiés dans le
    /// composant. Pure — testée directement en unitaire.
    /// </summary>
    internal static IReadOnlyList<string> ValidateRoleSelection(
        bool isPlayer, bool isCoach, bool isManager, bool isVolunteer, int playerTeamCount, int coachTeamCount)
    {
        var errors = new List<string>();

        if (!isPlayer && !isCoach && !isManager && !isVolunteer)
        {
            errors.Add("Coche au moins un Rôle.");
        }

        if ((isPlayer || isCoach) && playerTeamCount == 0 && coachTeamCount == 0)
        {
            errors.Add("Coche au moins une Équipe pour Joueur ou Entraîneur.");
        }

        return errors;
    }

    /// <summary>Toutes les lignes `user_role` (table `user_role`, issue #155/RBAC), pour résoudre les Rôles globaux de l'écran Membres (issue #180).</summary>
    public async Task<IReadOnlyList<UserRoleRow>> LoadAllUserRolesAsync()
    {
        var userRoles = await _client.From<UserRoleRow>().Get();
        return userRoles.Models;
    }

    /// <summary>Charge et assemble les lignes de l'écran Membres (issue #180) — voir <see cref="BuildMemberListRows"/>.</summary>
    public async Task<IReadOnlyList<MemberListRow>> LoadMemberListRowsAsync(IReadOnlyList<TeamRow> teams)
    {
        var users = await LoadAllUsersAsync();
        var memberships = await LoadAllMembershipsAsync();
        var roles = await LoadRolesAsync();
        var userRoles = await LoadAllUserRolesAsync();
        return BuildMemberListRows(users, memberships, teams, roles, userRoles);
    }

    /// <summary>
    /// Normalise un nom pour la recherche de l'écran Membres (issue #180) : insensible à la casse
    /// et aux accents (ex. "elodie" retrouve "Élodie"). Décompose les caractères accentués
    /// (NFD) puis retire les marques diacritiques avant de passer en majuscules invariantes.
    /// Pure — testée directement en unitaire.
    /// </summary>
    internal static string NormalizeForSearch(string value)
    {
        var decomposed = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(c);
            }
        }

        return builder.ToString().ToUpperInvariant();
    }

    /// <summary>
    /// Construit la liste des lignes de l'écran Membres (issue #180) : une ligne par `user`, avec
    /// ses Rôles globaux (Bénévole/Responsable/Admin, table `user_role`), ses Rôles par Équipe
    /// (Joueur/Entraîneur, table `membership`) et son Blocage (issue #181, sous-section réservée
    /// `gerer_utilisateurs` de la fiche Membre) — même construction de colonnes Équipe que
    /// <see cref="BuildMemberRows"/>. Pure — testée directement en unitaire.
    /// </summary>
    internal static List<MemberListRow> BuildMemberListRows(
        IReadOnlyList<UserRow> users,
        IReadOnlyList<MembershipRow> memberships,
        IReadOnlyList<TeamRow> teams,
        IReadOnlyList<RoleRow> roles,
        IReadOnlyList<UserRoleRow> userRoles)
    {
        var orderedTeams = teams.OrderBy(t => t.Name, StringComparer.Ordinal).ToList();
        var roleNameById = roles.ToDictionary(r => r.Id, r => r.Name);
        var globalRoleNamesByUserId = userRoles
            .ToLookup(ur => ur.UserId, ur => roleNameById.GetValueOrDefault(ur.RoleId));

        return users
            .OrderBy(u => u.DisplayName, StringComparer.Ordinal)
            .Select(user =>
            {
                var activeRolesByTeam = memberships
                    .Where(m => m.UserId == user.Id && m.EndDate is null)
                    .ToLookup(m => m.TeamId, m => roleNameById.GetValueOrDefault(m.RoleId));

                var teamRoles = orderedTeams
                    .Select(team => new MemberTeamRoleCell(
                        team.Id,
                        team.Name,
                        activeRolesByTeam[team.Id].Contains("player"),
                        activeRolesByTeam[team.Id].Contains("coach")))
                    .ToList();

                var globalRoleNames = globalRoleNamesByUserId[user.Id];
                return new MemberListRow(
                    user.Id,
                    user.DisplayName,
                    IsAdmin: globalRoleNames.Contains("admin"),
                    IsManager: globalRoleNames.Contains("manager"),
                    IsVolunteer: globalRoleNames.Contains("volunteer"),
                    user.Blocked,
                    teamRoles);
            })
            .ToList();
    }

    /// <summary>
    /// Applique la recherche par nom (insensible casse/accents, <see cref="NormalizeForSearch"/>)
    /// et le filtre Équipe (<see cref="MemberTeamFilter"/>) de l'écran Membres (issue #180) — les
    /// deux combinés (ET), sans retrier (déjà trié par <see cref="BuildMemberListRows"/>). Pure —
    /// testée directement en unitaire.
    /// </summary>
    internal static IReadOnlyList<MemberListRow> FilterMemberListRows(
        IReadOnlyList<MemberListRow> rows, string search, MemberTeamFilter filter)
    {
        var needle = NormalizeForSearch(search);
        return rows
            .Where(r => needle.Length == 0 || NormalizeForSearch(r.DisplayName).Contains(needle))
            .Where(r => MatchesTeamFilter(r, filter))
            .ToList();
    }

    private static bool MatchesTeamFilter(MemberListRow row, MemberTeamFilter filter) => filter.Kind switch
    {
        MemberTeamFilterKind.All => true,
        MemberTeamFilterKind.Unassigned => row.TeamRoles.All(t => !t.IsPlayer && !t.IsCoach),
        MemberTeamFilterKind.Team => row.TeamRoles.Any(t => t.TeamId == filter.TeamId && (t.IsPlayer || t.IsCoach)),
        _ => throw new ArgumentOutOfRangeException(nameof(filter)),
    };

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

    /// <summary>
    /// Charge et assemble la section Taux de présence de l'écran Membres pour une Équipe (issue
    /// #121, résolution #95) — voir <see cref="BuildAttendanceStatsRows"/>.
    /// </summary>
    public async Task<IReadOnlyList<AttendanceStatsRow>> LoadAttendanceStatsAsync(Guid teamId)
    {
        var trainings = (await _client.From<TrainingRow>().Where(t => t.TeamId == teamId).Get()).Models;
        var matches = (await _client.From<MatchRow>().Where(m => m.TeamId == teamId).Get()).Models;
        var responses = (await _client.From<ResponseRow>().Get()).Models;
        var selections = (await _client.From<MatchSelectionRow>().Get()).Models;
        var memberships = (await _client.From<MembershipRow>().Where(m => m.TeamId == teamId).Get()).Models;
        var users = await LoadAllUsersAsync();
        var roles = await LoadRolesAsync();

        return BuildAttendanceStatsRows(users, memberships, roles, teamId, trainings, matches, responses, selections, DateTime.UtcNow);
    }

    /// <summary>
    /// Construit la section Taux de présence de l'écran Statistiques (issue #121, résolution #95) :
    /// une ligne par Utilisateur ayant une Adhésion Joueur active sur l'Équipe, avec son Taux de
    /// présence Entraînement, son décompte de Sélections Match, et sa Fiabilité (a-t-il répondu du
    /// tout aux Rdv passés, retour utilisateur post-livraison), sur la Saison en cours
    /// (<see cref="Season"/>). Pure — testée directement en unitaire.
    /// </summary>
    internal static List<AttendanceStatsRow> BuildAttendanceStatsRows(
        IReadOnlyList<UserRow> users,
        IReadOnlyList<MembershipRow> memberships,
        IReadOnlyList<RoleRow> roles,
        Guid teamId,
        IReadOnlyList<TrainingRow> trainings,
        IReadOnlyList<MatchRow> matches,
        IReadOnlyList<ResponseRow> responses,
        IReadOnlyList<MatchSelectionRow> selections,
        DateTime now)
    {
        var displayNameByUserId = users.ToDictionary(u => u.Id, u => u.DisplayName);
        var playerRoleId = roles.Single(r => r.Name == "player").Id;
        var activePlayerUserIds = memberships
            .Where(m => m.TeamId == teamId && m.RoleId == playerRoleId && m.EndDate is null)
            .Select(m => m.UserId)
            .Distinct()
            .ToList();

        var seasonStartDate = Season.StartDateFor(now);

        var pastTrainingIds = trainings
            .Where(t => t.TeamId == teamId && !t.Cancelled && t.StartsAt >= seasonStartDate && t.StartsAt < now)
            .Select(t => t.Id)
            .ToHashSet();
        var totalTrainingCount = pastTrainingIds.Count;

        var presentTrainingCountByUserId = responses
            .Where(r => r.UserId is not null && r.TrainingId is { } trainingId
                && pastTrainingIds.Contains(trainingId) && r.Value == "present")
            .GroupBy(r => r.UserId!.Value)
            .ToDictionary(g => g.Key, g => g.Count());

        var seasonMatchIds = matches
            .Where(m => m.TeamId == teamId && m.StartsAt is { } startsAt && startsAt >= seasonStartDate)
            .Select(m => m.Id)
            .ToHashSet();
        var responseById = responses.ToDictionary(r => r.Id);

        var selectionCountByUserId = selections
            .Where(s => responseById.TryGetValue(s.ResponseId, out var response)
                && response.UserId is not null && response.MatchId is { } matchId && seasonMatchIds.Contains(matchId))
            .GroupBy(s => responseById[s.ResponseId].UserId!.Value)
            .ToDictionary(g => g.Key, g => g.Count());

        // Fiabilité (retour utilisateur post-livraison) : a-t-il répondu du tout — Présent ou
        // Absent, peu importe lequel — sur les Rdv (Entraînement + Match) passés de la Saison,
        // Entraînement/Match annulé exclu (jamais sollicité de Réponse, CONTEXT.md § Annulation).
        var pastMatchIds = matches
            .Where(m => m.TeamId == teamId && !m.Cancelled && m.StartsAt is { } startsAt
                && startsAt >= seasonStartDate && startsAt < now)
            .Select(m => m.Id)
            .ToHashSet();
        var totalRdvCount = pastTrainingIds.Count + pastMatchIds.Count;

        var respondedRdvCountByUserId = responses
            .Where(r => r.UserId is not null
                && ((r.TrainingId is { } trainingId && pastTrainingIds.Contains(trainingId))
                    || (r.MatchId is { } matchId && pastMatchIds.Contains(matchId))))
            .GroupBy(r => r.UserId!.Value)
            .ToDictionary(g => g.Key, g => g.Count());

        return activePlayerUserIds
            .Select(userId => new AttendanceStatsRow(
                userId,
                displayNameByUserId.GetValueOrDefault(userId, "?"),
                presentTrainingCountByUserId.GetValueOrDefault(userId),
                totalTrainingCount,
                selectionCountByUserId.GetValueOrDefault(userId),
                respondedRdvCountByUserId.GetValueOrDefault(userId),
                totalRdvCount))
            .OrderBy(r => r.DisplayName, StringComparer.Ordinal)
            .ToList();
    }
}

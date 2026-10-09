using HandballAsb.Web.Caching;
using HandballAsb.Web.Models;
using HandballAsb.Web.Users;

namespace HandballAsb.Web.Profile;

/// <summary>
/// Écran Profil (spec #56/#57, issue #60) : nom d'affichage self-service, email en lecture seule
/// (fourni par la session, pas lu ici) et tableau des Adhésions actives de l'Utilisateur courant.
/// </summary>
public sealed class ProfileService
{
    private readonly IProfileStore _store;
    private readonly ReferenceDataService _referenceData;

    public ProfileService(IProfileStore store, ReferenceDataService referenceData)
    {
        _store = store;
        _referenceData = referenceData;
    }

    /// <summary>Ligne `user` de l'Utilisateur courant (nom d'affichage).</summary>
    public async Task<UserRow> LoadOwnUserAsync(Guid userId) =>
        await _store.FindUserAsync(userId)
            ?? throw new InvalidOperationException($"Utilisateur {userId} introuvable.");

    /// <summary>Tableau des Adhésions actives de l'Utilisateur courant (spec #56).</summary>
    public async Task<IReadOnlyList<ProfileMembershipRow>> LoadActiveMembershipsAsync(Guid userId)
    {
        var memberships = await _store.LoadMembershipsAsync(userId);
        if (memberships.Count == 0)
        {
            return [];
        }

        var teamNameById = await _store.LoadTeamNamesAsync();
        var roleNameById = await _store.LoadRoleNamesAsync();
        return BuildMembershipRows(memberships, teamNameById, roleNameById);
    }

    /// <summary>
    /// Modifie le nom d'affichage de l'Utilisateur courant (self-service strict, spec #56).
    /// L'unicité globale reste imposée par la contrainte `user.display_name unique` déjà en base —
    /// <see cref="DisplayNameAlreadyTakenException"/> si elle est violée.
    /// </summary>
    public async Task UpdateDisplayNameAsync(Guid userId, string displayName)
    {
        var normalized = DisplayNameValidator.Normalize(displayName);

        var user = await LoadOwnUserAsync(userId);
        user.DisplayName = normalized;

        await _store.UpdateUserAsync(user);
        _referenceData.Invalidate();
    }

    /// <summary>
    /// Regroupe les Adhésions actives (end_date non passée) par Équipe, avec les Rôles qui y sont
    /// détenus (spec #56 : un joueur-entraîneur coche les deux colonnes). Pure — testée directement en unitaire.
    /// </summary>
    internal static List<ProfileMembershipRow> BuildMembershipRows(
        IReadOnlyList<MembershipRow> memberships,
        IReadOnlyDictionary<Guid, string> teamNameById,
        IReadOnlyDictionary<Guid, string> roleNameById)
    {
        return memberships
            .Where(m => m.EndDate is null)
            .GroupBy(m => m.TeamId)
            .Select(g => new ProfileMembershipRow(
                teamNameById.GetValueOrDefault(g.Key, "?"),
                g.Any(m => roleNameById.GetValueOrDefault(m.RoleId) == "player"),
                g.Any(m => roleNameById.GetValueOrDefault(m.RoleId) == "coach")))
            .OrderBy(r => r.TeamName, StringComparer.Ordinal)
            .ToList();
    }
}

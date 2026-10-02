using HandballAsb.Web.Caching;
using HandballAsb.Web.Models;
using HandballAsb.Web.Users;
using Supabase.Postgrest.Exceptions;

namespace HandballAsb.Web.Profile;

/// <summary>
/// Écran Profil (spec #56/#57, issue #60) : nom d'affichage self-service, email en lecture seule
/// (fourni par la session, pas lu ici) et tableau des Adhésions actives de l'Utilisateur courant.
/// </summary>
public sealed class ProfileService
{
    private readonly Supabase.Client _client;
    private readonly ReferenceDataService _referenceData;

    public ProfileService(Supabase.Client client, ReferenceDataService referenceData)
    {
        _client = client;
        _referenceData = referenceData;
    }

    /// <summary>Ligne `user` de l'Utilisateur courant (nom d'affichage).</summary>
    public async Task<UserRow> LoadOwnUserAsync(Guid userId) =>
        await _client.From<UserRow>().Where(u => u.Id == userId).Single()
            ?? throw new InvalidOperationException($"Utilisateur {userId} introuvable.");

    /// <summary>Tableau des Adhésions actives de l'Utilisateur courant (spec #56).</summary>
    public async Task<IReadOnlyList<ProfileMembershipRow>> LoadActiveMembershipsAsync(Guid userId)
    {
        var memberships = (await _client.From<MembershipRow>().Where(m => m.UserId == userId).Get()).Models;
        if (memberships.Count == 0)
        {
            return [];
        }

        // Table entière plutôt qu'un filtre IN (...) : même choix que TrainingService.LoadUpcomingAsync,
        // club ~30 personnes/quelques Équipes, plus simple à lire.
        var teamNameById = (await _client.From<TeamRow>().Get()).Models.ToDictionary(t => t.Id, t => t.Name);
        var roleNameById = (await _client.From<RoleRow>().Get()).Models.ToDictionary(r => r.Id, r => r.Name);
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

        try
        {
            await _client.From<UserRow>().Where(u => u.Id == userId).Update(user);
            _referenceData.Invalidate();
        }
        // 409 Conflict : réponse Postgrest pour une violation de contrainte unique
        // (`user.display_name unique`, spec #56) — https://postgrest.org/en/stable/references/errors.html.
        catch (PostgrestException ex) when (ex.StatusCode == 409)
        {
            throw new DisplayNameAlreadyTakenException(normalized);
        }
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

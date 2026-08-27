using HandballAsb.Web.Models;
using Supabase.Postgrest.Exceptions;

namespace HandballAsb.Web.Profile;

/// <summary>
/// Écran Profil (spec #56/#57, issue #60) : nom d'affichage self-service, email en lecture seule
/// (fourni par la session, pas lu ici) et tableau des Adhésions actives de l'Utilisateur courant.
/// </summary>
public sealed class ProfileService
{
    private const int DisplayNameMaxLength = 50;

    private readonly Supabase.Client _client;

    public ProfileService(Supabase.Client client)
    {
        _client = client;
    }

    /// <summary>Ligne `user` de l'Utilisateur courant (nom d'affichage, flag Admin).</summary>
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
        return BuildMembershipRows(memberships, teamNameById);
    }

    /// <summary>
    /// Modifie le nom d'affichage de l'Utilisateur courant (self-service strict, spec #56).
    /// L'unicité globale reste imposée par la contrainte `user.display_name unique` déjà en base —
    /// <see cref="DisplayNameAlreadyTakenException"/> si elle est violée.
    /// </summary>
    public async Task UpdateDisplayNameAsync(Guid userId, string displayName)
    {
        var normalized = NormalizeDisplayName(displayName);

        var user = await LoadOwnUserAsync(userId);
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
    /// Valide et normalise un nom d'affichage saisi (spec #56 : non vide après trim, longueur max
    /// ~50 caractères, aucune restriction de caractères). Pure — testée directement en unitaire.
    /// </summary>
    internal static string NormalizeDisplayName(string displayName)
    {
        var trimmed = displayName.Trim();
        if (trimmed.Length == 0)
        {
            throw new ArgumentException("Le nom d'affichage ne peut pas être vide.", nameof(displayName));
        }

        if (trimmed.Length > DisplayNameMaxLength)
        {
            throw new ArgumentException(
                $"Le nom d'affichage ne peut pas dépasser {DisplayNameMaxLength} caractères.", nameof(displayName));
        }

        return trimmed;
    }

    /// <summary>
    /// Regroupe les Adhésions actives (end_date non passée) par Équipe, avec les Rôles qui y sont
    /// détenus (spec #56 : un joueur-entraîneur coche les deux colonnes). Pure — testée directement en unitaire.
    /// </summary>
    internal static List<ProfileMembershipRow> BuildMembershipRows(
        IReadOnlyList<MembershipRow> memberships, IReadOnlyDictionary<Guid, string> teamNameById)
    {
        return memberships
            .Where(m => m.EndDate is null)
            .GroupBy(m => m.TeamId)
            .Select(g => new ProfileMembershipRow(
                teamNameById.GetValueOrDefault(g.Key, "?"),
                g.Any(m => m.Role == "player"),
                g.Any(m => m.Role == "coach")))
            .OrderBy(r => r.TeamName, StringComparer.Ordinal)
            .ToList();
    }
}

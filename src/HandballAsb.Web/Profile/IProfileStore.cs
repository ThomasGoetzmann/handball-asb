using HandballAsb.Web.Models;

namespace HandballAsb.Web.Profile;

/// <summary>
/// Accès aux données de l'écran Profil : seam de <see cref="ProfileService"/>,
/// avec l'adapter Supabase en production et un adapter en mémoire en test.
/// </summary>
public interface IProfileStore
{
    Task<UserRow?> FindUserAsync(Guid userId);

    /// <summary>Toutes les Adhésions de l'Utilisateur, actives et retirées.</summary>
    Task<IReadOnlyList<MembershipRow>> LoadMembershipsAsync(Guid userId);

    Task<IReadOnlyDictionary<Guid, string>> LoadTeamNamesAsync();

    Task<IReadOnlyDictionary<Guid, string>> LoadRoleNamesAsync();

    /// <summary>
    /// Enregistre la ligne `user`.
    /// <see cref="DisplayNameAlreadyTakenException"/> si le nom d'affichage est déjà pris.
    /// </summary>
    Task UpdateUserAsync(UserRow user);
}

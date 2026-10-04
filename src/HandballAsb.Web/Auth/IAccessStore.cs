namespace HandballAsb.Web.Auth;

/// <summary>Seam d'accès aux données de visibilité/Permissions : Supabase en prod, en mémoire en test.</summary>
public interface IAccessStore
{
    Task<bool> HasPermissionAsync(Guid userId, string permissionName);

    /// <summary>Équipes visibles de l'Utilisateur courant, avec ses Rôles par Équipe, triées par nom.</summary>
    Task<IReadOnlyList<TeamOption>> LoadTeamOptionsAsync();

    Task<bool> HasActiveMembershipAsync(Guid userId);
}

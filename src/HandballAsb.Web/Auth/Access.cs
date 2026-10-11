using HandballAsb.Web.Caching;

namespace HandballAsb.Web.Auth;

/// <summary>
/// Qui voit quelles Équipes et quelles entrées de navigation ou d'écran, en un seul endroit.
/// Les Permissions restent calculées côté base (ADR-0001) : aucun Rôle n'est déduit en C#.
/// Gate l'affichage seulement, RLS reste le point d'application réel.
/// </summary>
public sealed class Access
{
    private readonly IAccessStore _store;
    private readonly ReferenceDataCache _cache;

    public Access(IAccessStore store, ReferenceDataCache cache)
    {
        _store = store;
        _cache = cache;
    }

    /// <summary>
    /// Équipes VISIBLES de l'Utilisateur pour les sélecteurs d'Équipe (issue #159) : Adhésion active,
    /// ou bypass <c>voir_statistiques</c> (Admin/Responsable). Filtré ici et non en RLS, car la RLS
    /// de <c>team</c> est ouverte à tout Utilisateur authentifié depuis le Calendrier (issues #190/#191).
    /// </summary>
    public Task<IReadOnlyList<TeamOption>> LoadTeamOptionsAsync(Guid userId) =>
        _cache.GetOrAddAsync($"team-options:{userId}", TimeSpan.FromSeconds(60), _store.LoadTeamOptionsAsync);

    /// <summary>
    /// L'Utilisateur a-t-il au moins une Équipe (Adhésion active, ou <c>voir_statistiques</c>) ?
    /// Gate global d'AppLayout (issue #159) et redirection de "/" (issue #191) : bon marché,
    /// contrairement à <see cref="LoadTeamOptionsAsync"/> qui calcule la visibilité PAR Équipe.
    /// </summary>
    public async Task<bool> HasAnyTeamAsync(Guid userId) =>
        await _store.HasPermissionAsync(userId, Permissions.VoirStatistiques)
        || await _store.HasActiveMembershipAsync(userId);

    /// <summary>Entrées « Équipe »/« Statistiques »/« Annuler » du menu ⚙, globales : existentiel sur toutes les Équipes.</summary>
    public Task<bool> CanManageRdvOnAnyTeamAsync(Guid userId) =>
        _store.HasPermissionAsync(userId, Permissions.GererRdv);

    public Task<bool> CanManageUsersAsync(Guid userId) =>
        _store.HasPermissionAsync(userId, Permissions.GererUtilisateurs);

    public Task<bool> CanTriggerScraperAsync(Guid userId) =>
        _store.HasPermissionAsync(userId, Permissions.DeclencherScraper);
}
#pragma warning disable CS0168

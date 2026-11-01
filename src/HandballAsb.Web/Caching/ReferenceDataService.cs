using HandballAsb.Web.Models;

namespace HandballAsb.Web.Caching;

/// <summary>
/// Lectures mises en cache des tables de référence (`user`, `role`, `team`, `competition`) que
/// presque chaque écran relisait en entier à chaque chargement, une fois par Équipe.
/// Les écritures qui les modifient appellent <see cref="Invalidate"/>.
/// </summary>
public sealed class ReferenceDataService
{
    private static readonly TimeSpan UsersTtl = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan StableTtl = TimeSpan.FromMinutes(5);

    private readonly Supabase.Client _client;
    private readonly ReferenceDataCache _cache;

    public ReferenceDataService(Supabase.Client client, ReferenceDataCache cache)
    {
        _client = client;
        _cache = cache;
    }

    public Task<IReadOnlyList<UserRow>> LoadUsersAsync() =>
        _cache.GetOrAddAsync<IReadOnlyList<UserRow>>("users", UsersTtl, async () => (await _client.From<UserRow>().Get()).Models);

    public Task<IReadOnlyList<TeamRow>> LoadTeamsAsync() =>
        _cache.GetOrAddAsync<IReadOnlyList<TeamRow>>("teams", StableTtl, async () => (await _client.From<TeamRow>().Get()).Models);

    public Task<IReadOnlyList<RoleRow>> LoadRolesAsync() =>
        _cache.GetOrAddAsync<IReadOnlyList<RoleRow>>("roles", StableTtl, async () => (await _client.From<RoleRow>().Get()).Models);

    public Task<IReadOnlyList<CompetitionRow>> LoadCompetitionsAsync(Guid teamId) =>
        _cache.GetOrAddAsync<IReadOnlyList<CompetitionRow>>(
            $"competitions:{teamId}", StableTtl, async () => (await _client.From<CompetitionRow>().Where(c => c.TeamId == teamId).Get()).Models);

    public async Task<RoleRow> LoadRoleAsync(string name) =>
        (await LoadRolesAsync()).Single(r => r.Name == name);

    /// <summary>
    /// Exécute une écriture sur `user`, `membership`, `user_role`, `team` ou `competition`, puis vide le cache.
    /// Un échec laisse le cache intact : rien n'a changé.
    /// </summary>
    public async Task WriteAsync(Func<Task> write)
    {
        await write();
        Invalidate();
    }

    /// <summary>Pour une écriture hors de ce service (Edge Function) : à appeler dès qu'elle a pu aboutir.</summary>
    public void Invalidate() => _cache.Clear();
}

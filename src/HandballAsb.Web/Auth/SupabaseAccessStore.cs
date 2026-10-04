using HandballAsb.Web.Models;

namespace HandballAsb.Web.Auth;

public sealed class SupabaseAccessStore : IAccessStore
{
    private readonly Supabase.Client _client;
    private readonly PermissionChecker _permissionChecker;

    public SupabaseAccessStore(Supabase.Client client, PermissionChecker permissionChecker)
    {
        _client = client;
        _permissionChecker = permissionChecker;
    }

    public Task<bool> HasPermissionAsync(Guid userId, string permissionName) =>
        _permissionChecker.HasPermissionAsync(userId, permissionName);

    public async Task<IReadOnlyList<TeamOption>> LoadTeamOptionsAsync()
    {
        // Visibilité et Rôles calculés côté base en un seul appel (RPC get_my_team_options),
        // plutôt que 3 RPC has_permission par Équipe : mêmes règles, triées par nom.
        var rows = await _client.Rpc<List<TeamOptionRpcRow>>("get_my_team_options", null) ?? [];
        return rows.Select(r => r.ToTeamOption()).ToList();
    }

    public async Task<bool> HasActiveMembershipAsync(Guid userId)
    {
        var memberships = await _client.From<MembershipRow>().Where(m => m.UserId == userId && m.EndDate == null).Get();
        return memberships.Models.Count > 0;
    }
}

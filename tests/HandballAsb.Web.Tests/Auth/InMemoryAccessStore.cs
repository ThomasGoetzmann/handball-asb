using HandballAsb.Web.Auth;

namespace HandballAsb.Web.Tests.Auth;

/// <summary>Adapter en mémoire de <see cref="IAccessStore"/>, second adapter du seam.</summary>
internal sealed class InMemoryAccessStore : IAccessStore
{
    public HashSet<string> GrantedPermissions { get; } = [];
    public List<TeamOption> TeamOptions { get; } = [];
    public bool HasMembership { get; set; }
    public int LoadTeamOptionsCalls { get; private set; }

    public Task<bool> HasPermissionAsync(Guid userId, string permissionName) =>
        Task.FromResult(GrantedPermissions.Contains(permissionName));

    public Task<IReadOnlyList<TeamOption>> LoadTeamOptionsAsync()
    {
        LoadTeamOptionsCalls++;
        return Task.FromResult<IReadOnlyList<TeamOption>>(TeamOptions.ToList());
    }

    public Task<bool> HasActiveMembershipAsync(Guid userId) => Task.FromResult(HasMembership);
}

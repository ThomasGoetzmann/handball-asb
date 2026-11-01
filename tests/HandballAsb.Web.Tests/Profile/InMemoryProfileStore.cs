using HandballAsb.Web.Models;
using HandballAsb.Web.Profile;

namespace HandballAsb.Web.Tests.Profile;

/// <summary>Adapter en mémoire d'<see cref="IProfileStore"/>, second adapter du seam.</summary>
internal sealed class InMemoryProfileStore : IProfileStore
{
    public List<UserRow> Users { get; } = [];
    public List<MembershipRow> Memberships { get; } = [];
    public Dictionary<Guid, string> TeamNames { get; } = [];
    public Dictionary<Guid, string> RoleNames { get; } = [];
    public List<UserRow> UpdatedUsers { get; } = [];

    public Task<UserRow?> FindUserAsync(Guid userId) =>
        Task.FromResult(Users.SingleOrDefault(u => u.Id == userId));

    public Task<IReadOnlyList<MembershipRow>> LoadMembershipsAsync(Guid userId) =>
        Task.FromResult<IReadOnlyList<MembershipRow>>(Memberships.Where(m => m.UserId == userId).ToList());

    public Task<IReadOnlyDictionary<Guid, string>> LoadTeamNamesAsync() =>
        Task.FromResult<IReadOnlyDictionary<Guid, string>>(TeamNames);

    public Task<IReadOnlyDictionary<Guid, string>> LoadRoleNamesAsync() =>
        Task.FromResult<IReadOnlyDictionary<Guid, string>>(RoleNames);

    public Task UpdateUserAsync(UserRow user)
    {
        UpdatedUsers.Add(user);
        Users.RemoveAll(u => u.Id == user.Id);
        Users.Add(user);
        return Task.CompletedTask;
    }
}

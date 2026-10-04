using HandballAsb.Web.Auth;
using HandballAsb.Web.Caching;
using HandballAsb.Web.Models;

namespace HandballAsb.Web.Rdv;

/// <summary>Adapter Supabase de <see cref="IRdvResponseStore"/>.</summary>
public sealed class SupabaseRdvResponseStore : IRdvResponseStore
{
    private readonly Supabase.Client _client;
    private readonly PermissionChecker _permissionChecker;
    private readonly ReferenceDataService _referenceData;

    public SupabaseRdvResponseStore(
        Supabase.Client client, PermissionChecker permissionChecker, ReferenceDataService referenceData)
    {
        _client = client;
        _permissionChecker = permissionChecker;
        _referenceData = referenceData;
    }

    public Task<bool> IsActivePlayerAsync(Guid teamId, Guid userId) =>
        _permissionChecker.HasPermissionAsync(userId, "renseigner_presence", teamId);

    public async Task<string?> FindTeamNameAsync(Guid teamId) =>
        (await _client.From<TeamRow>().Where(t => t.Id == teamId).Single())?.Name;

    public async Task<ActivePlayers> LoadActivePlayersAsync(Guid teamId)
    {
        var membershipsTask = _client.From<MembershipRow>().Where(m => m.TeamId == teamId).Get();
        var usersTask = _referenceData.LoadUsersAsync();
        var playerRoleTask = _referenceData.LoadRoleAsync("player");
        await Task.WhenAll(membershipsTask, usersTask, playerRoleTask);

        var userIds = membershipsTask.Result.Models
            .Where(m => m.RoleId == playerRoleTask.Result.Id && m.EndDate is null)
            .Select(m => m.UserId)
            .Distinct()
            .ToList();
        return new ActivePlayers(userIds, usersTask.Result.ToDictionary(u => u.Id, u => u.DisplayName));
    }

    public Task<ResponseRow?> FindResponseAsync(RdvKind kind, Guid rdvId, Guid userId) => kind switch
    {
        RdvKind.Training => _client.From<ResponseRow>().Where(r => r.UserId == userId && r.TrainingId == rdvId).Single(),
        _ => _client.From<ResponseRow>().Where(r => r.UserId == userId && r.MatchId == rdvId).Single(),
    };

    public Task InsertResponseAsync(ResponseRow response) => _client.From<ResponseRow>().Insert(response);

    public Task UpdateResponseAsync(ResponseRow response) =>
        _client.From<ResponseRow>().Where(r => r.Id == response.Id).Update(response);

    public Task DeleteResponseAsync(RdvKind kind, Guid rdvId, Guid userId) => kind switch
    {
        RdvKind.Training => _client.From<ResponseRow>().Where(r => r.UserId == userId && r.TrainingId == rdvId).Delete(),
        _ => _client.From<ResponseRow>().Where(r => r.UserId == userId && r.MatchId == rdvId).Delete(),
    };

    public Task DeleteSelectionAsync(Guid responseId) =>
        _client.From<MatchSelectionRow>().Where(s => s.ResponseId == responseId).Delete();
}

using HandballAsb.Web.Models;
using HandballAsb.Web.Rdv;

namespace HandballAsb.Web.Tests.Rdv;

/// <summary>Adapter en mémoire de <see cref="IRdvResponseStore"/>, pour tester <see cref="RdvResponses"/>.</summary>
internal sealed class InMemoryRdvResponseStore : IRdvResponseStore
{
    public HashSet<Guid> Players { get; } = [];
    public string? TeamName { get; set; }
    public List<ResponseRow> Responses { get; } = [];
    public HashSet<Guid> SelectedResponseIds { get; } = [];
    public List<ResponseRow> UpdatedResponses { get; } = [];

    public Task<bool> IsActivePlayerAsync(Guid teamId, Guid userId) => Task.FromResult(Players.Contains(userId));

    public Task<string?> FindTeamNameAsync(Guid teamId) => Task.FromResult(TeamName);

    public Task<ActivePlayers> LoadActivePlayersAsync(Guid teamId) =>
        Task.FromResult(new ActivePlayers([], new Dictionary<Guid, string>()));

    public Task<ResponseRow?> FindResponseAsync(RdvKind kind, Guid rdvId, Guid userId) =>
        Task.FromResult(Responses.SingleOrDefault(r => r.UserId == userId && RdvIdOf(kind, r) == rdvId));

    public Task<List<ResponseRow>> LoadResponsesAsync(RdvKind kind, IReadOnlyList<Guid> rdvIds) =>
        Task.FromResult(Responses.Where(r => rdvIds.Contains(RdvIdOf(kind, r)!.Value)).ToList());

    public Task<Dictionary<Guid, DateTime>> LoadSelectedAtByResponseIdAsync(IReadOnlyList<Guid> responseIds) =>
        Task.FromResult(responseIds.Where(SelectedResponseIds.Contains).ToDictionary(id => id, _ => DateTime.UnixEpoch));

    public Task InsertResponseAsync(ResponseRow response)
    {
        response.Id = Guid.NewGuid();
        Responses.Add(response);
        return Task.CompletedTask;
    }

    public Task UpdateResponseAsync(ResponseRow response)
    {
        UpdatedResponses.Add(response);
        return Task.CompletedTask;
    }

    public Task DeleteResponseAsync(RdvKind kind, Guid rdvId, Guid userId)
    {
        Responses.RemoveAll(r => r.UserId == userId && RdvIdOf(kind, r) == rdvId);
        return Task.CompletedTask;
    }

    public Task DeleteSelectionAsync(Guid responseId)
    {
        SelectedResponseIds.Remove(responseId);
        return Task.CompletedTask;
    }

    private static Guid? RdvIdOf(RdvKind kind, ResponseRow response) =>
        kind == RdvKind.Training ? response.TrainingId : response.MatchId;
}

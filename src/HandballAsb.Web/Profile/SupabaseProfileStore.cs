using HandballAsb.Web.Models;
using Supabase.Postgrest.Exceptions;

namespace HandballAsb.Web.Profile;

public sealed class SupabaseProfileStore : IProfileStore
{
    private readonly Supabase.Client _client;

    public SupabaseProfileStore(Supabase.Client client)
    {
        _client = client;
    }

    public async Task<UserRow?> FindUserAsync(Guid userId) =>
        await _client.From<UserRow>().Where(u => u.Id == userId).Single();

    public async Task<IReadOnlyList<MembershipRow>> LoadMembershipsAsync(Guid userId) =>
        (await _client.From<MembershipRow>().Where(m => m.UserId == userId).Get()).Models;

    // Table entière plutôt qu'un filtre IN (...) : même choix que TrainingService.LoadUpcomingAsync,
    // club ~30 personnes/quelques Équipes, plus simple à lire.
    public async Task<IReadOnlyDictionary<Guid, string>> LoadTeamNamesAsync() =>
        (await _client.From<TeamRow>().Get()).Models.ToDictionary(t => t.Id, t => t.Name);

    public async Task<IReadOnlyDictionary<Guid, string>> LoadRoleNamesAsync() =>
        (await _client.From<RoleRow>().Get()).Models.ToDictionary(r => r.Id, r => r.Name);

    public async Task UpdateUserAsync(UserRow user)
    {
        try
        {
            await _client.From<UserRow>().Where(u => u.Id == user.Id).Update(user);
        }
        // 409 Conflict : réponse Postgrest pour une violation de contrainte unique
        // (`user.display_name unique`, spec #56) — https://postgrest.org/en/stable/references/errors.html.
        catch (PostgrestException ex) when (ex.StatusCode == 409)
        {
            throw new DisplayNameAlreadyTakenException(user.DisplayName);
        }
    }
}

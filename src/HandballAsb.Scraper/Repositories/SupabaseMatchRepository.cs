using HandballAsb.Scraper.Models;
using Supabase.Postgrest;

namespace HandballAsb.Scraper.Repositories;

/// <summary>Upsert `match` par `ext_match_id` (clé stable FFHB, unique sur toute la plateforme — spec §6.3).</summary>
public sealed class SupabaseMatchRepository(Supabase.Client client) : IMatchRepository
{
    public async Task<IReadOnlySet<string>> GetManuallyLockedExtMatchIdsAsync(
        IReadOnlyCollection<string> extMatchIds, CancellationToken cancellationToken = default)
    {
        if (extMatchIds.Count == 0)
        {
            return new HashSet<string>();
        }

        var locked = await client.From<MatchRow>()
            .Filter(m => m.ExtMatchId!, Constants.Operator.In, extMatchIds.ToList())
            .Filter(m => m.Source, Constants.Operator.Equals, "manual")
            .Get(cancellationToken);

        return locked.Models.Select(m => m.ExtMatchId!).ToHashSet();
    }

    public Task UpsertAsync(IReadOnlyList<MatchRow> matches, CancellationToken cancellationToken = default) =>
        client.From<MatchRow>().Upsert(
            matches.ToList(),
            new QueryOptions { OnConflict = "ext_match_id" },
            cancellationToken);
}

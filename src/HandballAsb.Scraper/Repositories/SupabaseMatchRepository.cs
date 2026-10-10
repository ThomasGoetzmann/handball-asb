using HandballAsb.Scraper.Models;
using Supabase.Postgrest;

namespace HandballAsb.Scraper.Repositories;

/// <summary>Upsert `match` par `ext_match_id` (clé stable FFHB, unique sur toute la plateforme — issue #13).</summary>
public sealed class SupabaseMatchRepository(Supabase.Client client) : IMatchRepository
{
    public async Task<IReadOnlyDictionary<string, ExistingMatch>> GetExistingByExtMatchIdAsync(
        IReadOnlyCollection<string> extMatchIds, CancellationToken cancellationToken = default)
    {
        if (extMatchIds.Count == 0)
        {
            return new Dictionary<string, ExistingMatch>();
        }

        var existing = await client.From<MatchRow>()
            .Filter(m => m.ExtMatchId!, Constants.Operator.In, extMatchIds.ToList())
            .Get(cancellationToken);

        return existing.Models.ToDictionary(m => m.ExtMatchId!, m => new ExistingMatch(m.Id, m.Source));
    }

    public Task UpsertAsync(IReadOnlyList<MatchRow> matches, CancellationToken cancellationToken = default) =>
        client.From<MatchRow>().Upsert(
            matches.ToList(),
            new QueryOptions { OnConflict = "ext_match_id" },
            cancellationToken);
}

using HandballAsb.Scraper.Models;

namespace HandballAsb.Scraper.Repositories;

/// <summary>`INSERT INTO scraper_run` via `service_role` (issue #120).</summary>
public sealed class SupabaseScraperRunRepository(Supabase.Client client) : IScraperRunRepository
{
    public async Task RecordAsync(bool success, int matchCount, CancellationToken cancellationToken = default)
    {
        await client.From<ScraperRunRow>().Insert(
            new ScraperRunRow { Success = success, MatchCount = matchCount },
            cancellationToken: cancellationToken);
    }
}

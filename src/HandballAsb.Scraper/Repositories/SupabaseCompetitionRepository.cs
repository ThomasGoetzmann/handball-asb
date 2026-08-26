using HandballAsb.Scraper.Models;

namespace HandballAsb.Scraper.Repositories;

/// <summary>`SELECT * FROM competition` via `service_role` (spec §6.3).</summary>
public sealed class SupabaseCompetitionRepository(Supabase.Client client) : ICompetitionRepository
{
    public async Task<IReadOnlyList<CompetitionRow>> GetAllAsync(CancellationToken cancellationToken = default) =>
        (await client.From<CompetitionRow>().Get(cancellationToken)).Models;
}

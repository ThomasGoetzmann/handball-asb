using HandballAsb.Scraper.Models;

namespace HandballAsb.Scraper.Repositories;

public interface IMatchRepository
{
    /// <summary>Parmi les ext_match_id donnés, ceux dont la ligne `match` a `source = 'manual'` en base
    /// (spec §3.2 : « Rdv manuels... jamais écrasé par une resynchronisation auto/scraping »).</summary>
    Task<IReadOnlySet<string>> GetManuallyLockedExtMatchIdsAsync(IReadOnlyCollection<string> extMatchIds, CancellationToken cancellationToken = default);

    Task UpsertAsync(IReadOnlyList<MatchRow> matches, CancellationToken cancellationToken = default);
}

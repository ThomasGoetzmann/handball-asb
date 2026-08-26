using HandballAsb.Scraper.Models;

namespace HandballAsb.Scraper.Repositories;

public interface ICompetitionRepository
{
    Task<IReadOnlyList<CompetitionRow>> GetAllAsync(CancellationToken cancellationToken = default);
}

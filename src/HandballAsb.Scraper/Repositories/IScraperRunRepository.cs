namespace HandballAsb.Scraper.Repositories;

public interface IScraperRunRepository
{
    Task RecordAsync(bool success, int matchCount, CancellationToken cancellationToken = default);
}

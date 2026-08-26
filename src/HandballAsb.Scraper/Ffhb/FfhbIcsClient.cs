namespace HandballAsb.Scraper.Ffhb;

public sealed class FfhbIcsClient(HttpClient http) : IFfhbIcsClient
{
    public async Task<IReadOnlyList<FfhbIcsEvent>> FetchAsync(string url, CancellationToken cancellationToken = default)
    {
        var ics = await http.GetStringAsync(url, cancellationToken);
        return FfhbIcsParser.Parse(ics);
    }
}

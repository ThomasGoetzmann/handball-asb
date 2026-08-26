namespace HandballAsb.Scraper.Ffhb;

public sealed class FfhbHtmlClient(HttpClient http) : IFfhbHtmlClient
{
    public async Task<RencontreListPayload> FetchAsync(string url, CancellationToken cancellationToken = default)
    {
        var html = await http.GetStringAsync(url, cancellationToken);
        var json = FfhbHtmlParser.ExtractComponentAttributes(html, "competitions---rencontre-list")
            ?? throw new FfhbScrapingException($"Composant competitions---rencontre-list absent de {url}.");
        return FfhbHtmlParser.ParseRencontreList(json);
    }
}

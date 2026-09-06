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

    public async Task<IReadOnlyList<FfhbPoule>> FetchPoulesAsync(string url, CancellationToken cancellationToken = default)
    {
        var html = await http.GetStringAsync(url, cancellationToken);
        var json = FfhbHtmlParser.ExtractComponentAttributes(html, "competitions---poule-selector")
            ?? throw new FfhbScrapingException($"Composant competitions---poule-selector absent de {url}.");
        return FfhbHtmlParser.ParsePouleSelector(json);
    }

    public async Task<IReadOnlyList<FfhbEquipe>> FetchEquipesAsync(string url, CancellationToken cancellationToken = default)
    {
        var html = await http.GetStringAsync(url, cancellationToken);
        var json = FfhbHtmlParser.ExtractComponentAttributes(html, "competitions---calendar-button")
            ?? throw new FfhbScrapingException($"Composant competitions---calendar-button absent de {url}.");
        return FfhbHtmlParser.ParseCalendarButtonEquipes(json);
    }
}

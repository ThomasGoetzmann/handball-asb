namespace HandballAsb.Scraper.Ffhb;

public interface IFfhbHtmlClient
{
    /// <summary>Télécharge une page FFHB (compétition ou journée) et en extrait le composant rencontre-list.</summary>
    Task<RencontreListPayload> FetchAsync(string url, CancellationToken cancellationToken = default);
}

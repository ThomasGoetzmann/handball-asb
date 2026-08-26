namespace HandballAsb.Scraper.Ffhb;

public interface IFfhbIcsClient
{
    /// <summary>Télécharge et parse le flux iCal officiel d'une compétition (matchs déjà datés uniquement).</summary>
    Task<IReadOnlyList<FfhbIcsEvent>> FetchAsync(string url, CancellationToken cancellationToken = default);
}

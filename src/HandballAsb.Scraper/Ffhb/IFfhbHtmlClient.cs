namespace HandballAsb.Scraper.Ffhb;

public interface IFfhbHtmlClient
{
    /// <summary>Télécharge une page FFHB (compétition ou journée) et en extrait le composant rencontre-list.</summary>
    Task<RencontreListPayload> FetchAsync(string url, CancellationToken cancellationToken = default);

    /// <summary>Télécharge la page racine d'une Compétition et en extrait la liste de ses poules (issue #157).</summary>
    Task<IReadOnlyList<FfhbPoule>> FetchPoulesAsync(string url, CancellationToken cancellationToken = default);

    /// <summary>
    /// Télécharge la page racine d'une Compétition et en extrait toutes ses équipes, toutes poules
    /// confondues (issue #157) — sert à identifier la ou les poules où joue le club.
    /// </summary>
    Task<IReadOnlyList<FfhbEquipe>> FetchEquipesAsync(string url, CancellationToken cancellationToken = default);
}

namespace HandballAsb.Scraper.Ffhb;

/// <summary>
/// Un match tel que listé par le composant HTML server-rendered <c>competitions---rencontre-list</c>
/// (research §1.2). Date null = pas encore fixée (cas majoritaire en début de saison, CONTEXT.md).
/// </summary>
public sealed record FfhbRencontre(
    string ExtRencontreId,
    DateTimeOffset? Date,
    string Equipe1Libelle,
    string Equipe2Libelle);

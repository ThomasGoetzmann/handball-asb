namespace HandballAsb.Scraper.Ffhb;

/// <summary>
/// Rupture de schéma côté FFHB (composant absent, champ attendu manquant) — issue #5/research
/// §5.3 : on doit échouer bruyamment plutôt qu'écrire des données vides ou fausses en base.
/// </summary>
public sealed class FfhbScrapingException(string message) : Exception(message);

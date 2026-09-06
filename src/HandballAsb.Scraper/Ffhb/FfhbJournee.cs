namespace HandballAsb.Scraper.Ffhb;

/// <summary>
/// Fenêtre de dates d'une journée de championnat FFHB (<c>poule.journees</c>, research §1.2 +
/// addendum 2026-09-06) — fixée par la FFHB pour chaque journée de la saison, y compris celles
/// dont aucun Match du Club n'est encore daté.
/// </summary>
public sealed record FfhbJournee(int Numero, DateTime DateDebut, DateTime DateFin);

namespace HandballAsb.Scraper.Ffhb;

/// <summary>
/// Une équipe engagée dans une Compétition FFHB, telle que listée par le composant
/// <c>competitions---calendar-button</c> — contrairement à <c>competitions---poule-selector</c>,
/// cette liste couvre toutes les poules de la Compétition en un seul appel. Sert uniquement à
/// retrouver la ou les poules où joue le club (issue #157), via <see cref="PouleId"/> (id interne
/// FFHB, <see cref="FfhbPoule.Id"/> — pas son <c>ext_pouleId</c>).
/// </summary>
public sealed record FfhbEquipe(string Libelle, string PouleId);

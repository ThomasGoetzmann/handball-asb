namespace HandballAsb.Scraper.Ffhb;

/// <summary>
/// Une poule d'une Compétition FFHB, telle que listée par le composant
/// <c>competitions---poule-selector</c> (issue #157). Une Compétition FFHB expose en pratique
/// systématiquement plusieurs poules géographiques (ex. 2 pour SM1, 3 pour SM2, 7 pour -13) même
/// quand le club n'en joue qu'une seule ; -11 est le seul cas où le club en joue 2 (deux squads du
/// club dans deux poules différentes de la même page). <see cref="Id"/> est l'id interne FFHB de la
/// poule — pas son <see cref="ExtPouleId"/> — utilisé uniquement pour la retrouver dans
/// <see cref="FfhbEquipe.PouleId"/> et déterminer si le club y joue.
/// </summary>
public sealed record FfhbPoule(string Id, string ExtPouleId, int JourneeCount, IReadOnlyList<FfhbJournee> Journees);

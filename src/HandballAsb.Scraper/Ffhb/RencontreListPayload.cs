namespace HandballAsb.Scraper.Ffhb;

/// <summary>
/// Contenu utile d'une page « journée » d'une poule FFHB (research §1.2). <c>JourneeCount</c> et
/// <c>Journees</c> (fenêtre <c>date_debut</c>/<c>date_fin</c> par journée, issue #158) viennent de
/// <c>poule.journees</c>, présent sur n'importe quelle page de la compétition (22 en pratique).
/// </summary>
public sealed record RencontreListPayload(
    string ExtPouleId,
    int JourneeCount,
    IReadOnlyList<FfhbJournee> Journees,
    IReadOnlyList<FfhbRencontre> Rencontres);

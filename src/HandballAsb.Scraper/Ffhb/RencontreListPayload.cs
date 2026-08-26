namespace HandballAsb.Scraper.Ffhb;

/// <summary>
/// Contenu utile d'une page « journée » d'une poule FFHB (research §1.2). <c>JourneeCount</c> vient
/// de <c>poule.journees</c>, présent sur n'importe quelle page de la compétition (22 en pratique).
/// </summary>
public sealed record RencontreListPayload(
    string ExtPouleId,
    int JourneeCount,
    IReadOnlyList<FfhbRencontre> Rencontres);

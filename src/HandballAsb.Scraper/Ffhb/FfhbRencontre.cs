namespace HandballAsb.Scraper.Ffhb;

/// <summary>
/// Un match tel que listé par le composant HTML server-rendered <c>competitions---rencontre-list</c>
/// (research §1.2). Date null = pas encore fixée (cas majoritaire en début de saison, CONTEXT.md).
/// JourneeNumero sert à positionner le Match à sa place naturelle tant qu'il n'est pas encore
/// daté (Journée, CONTEXT.md, issue #158) — toujours présent, même sans Date.
/// </summary>
public sealed record FfhbRencontre(
    string ExtRencontreId,
    DateTimeOffset? Date,
    string Equipe1Libelle,
    string Equipe2Libelle,
    int JourneeNumero);

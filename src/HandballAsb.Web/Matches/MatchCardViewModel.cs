namespace HandballAsb.Web.Matches;

/// <summary>
/// Un Présent au Match, avec son identité (issue #118) — nécessaire pour cocher/décocher sa
/// Sélection sur <c>/matchs/{id}/selection</c> et pour scinder le breakdown "Présents" en
/// Sélectionnés / non-sélectionnés sur <see cref="Components.Matches.MatchCard"/>. SelectedAt
/// (null si non sélectionné) ordonne l'affichage de la pastille de rang sur l'écran de Sélection.
/// </summary>
public sealed record PresentPlayer(Guid UserId, Guid ResponseId, string Name, bool Selected, DateTime? SelectedAt);

/// <summary>
/// Une carte Match affichée à l'écran, avec les Réponses agrégées (spec §7.1, issue #22).
/// Contrairement à l'Entraînement, un Match est toujours une ligne réelle (seed ou scraper,
/// jamais généré côté client) : pas d'équivalent occurrence virtuelle, donc pas de MatchId nul.
/// StartsAt nul = pas encore fixé, pas encore un Rdv (CONTEXT.md) — trié à sa place naturelle avec
/// les Matchs déjà datés grâce à EstimatedWindowStart/End (Journée, issue #158), plus de section à
/// part. Pas un modèle Postgrest : construit par <see cref="MatchService"/> à partir de plusieurs
/// tables.
/// </summary>
// Source pilote l'affichage de "Modifier" (issue #27, réservé aux Matchs manuels — un Match scrapé
// se corrige via le re-scrape, pas ici). Finished (état "Terminé", issue #137) est indépendant du
// réglage "Cacher les rdv passés" qui gouverne la présence même de la carte dans la liste : vrai
// dès que StartsAt est dépassé (un Match n'a pas de fin), quel que soit ce réglage.
// EstimatedWindowStart/End (nul hors source=ffhb_scraping) sert à MatchCard.FormatDate tant que
// StartsAt n'est pas encore connu.
public sealed record MatchCardViewModel(
    Guid MatchId,
    DateTime? StartsAt,
    string CompetitionLabel,
    string? Opponent,
    bool? IsHome,
    string? Location,
    double? LocationLat,
    double? LocationLon,
    DateTime? EstimatedWindowStart,
    DateTime? EstimatedWindowEnd,
    string Source,
    bool Cancelled,
    bool Finished,
    IReadOnlyList<PresentPlayer> PresentPlayers,
    IReadOnlyList<string> AbsentNames,
    IReadOnlyList<string> UnknownNames,
    string? MyResponse);

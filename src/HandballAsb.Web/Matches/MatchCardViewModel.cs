using HandballAsb.Web.Rdv;

namespace HandballAsb.Web.Matches;

/// <summary>
/// Une carte Match affichée à l'écran, avec les Réponses agrégées (issues #6 et #22).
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
// InProgress (état "En cours") : StartsAt dépassé depuis moins de ~2 h (RdvVisibility.MatchApproximateDuration) ;
// remplace le badge "Terminé" sur la carte, mais Finished reste vrai (Réponse figée dès le début).
// EstimatedWindowStart/End (nul hors source=ffhb_scraping) sert à MatchCard.FormatDate tant que
// StartsAt n'est pas encore connu. CompetitionId et TeamId (issue #160) identifient respectivement
// la Compétition (filtre par chip) et l'Équipe propriétaire (vue combinée multi-Équipe, "Tous") de
// la carte — jamais affichés en pastille d'Équipe sur MatchCard, contrairement à TrainingCard
// (résolution #147/#160 : seule la pastille de Compétition existante reste visible côté Match).
public sealed record MatchCardViewModel(
    Guid MatchId,
    DateTime? StartsAt,
    Guid CompetitionId,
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
    bool InProgress,
    Guid TeamId,
    IReadOnlyList<PresentPlayer> PresentPlayers,
    IReadOnlyList<string> AbsentNames,
    IReadOnlyList<string> UnknownNames,
    string? MyResponse);

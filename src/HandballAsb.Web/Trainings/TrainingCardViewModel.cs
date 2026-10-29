namespace HandballAsb.Web.Trainings;

/// <summary>
/// Une carte Entraînement affichée à l'écran — occurrence virtuelle (<see cref="TrainingId"/> nul)
/// ou déjà matérialisée, avec les Réponses agrégées (issues #11 et #6). Pas un modèle Postgrest :
/// construit par <see cref="TrainingService"/> à partir de plusieurs tables.
/// </summary>
// Source nul pour une occurrence encore virtuelle (jamais manuelle, voir TrainingService.MaterializeAsync) ;
// une valeur de TrainingSource une fois matérialisée — pilote l'affichage de "Modifier" (issue #27,
// réservé aux Entraînements manuels). Finished (état "Terminé", issue #137) est indépendant du
// réglage "Cacher les rdv passés" qui gouverne la présence même de la carte dans la liste : vrai
// dès que EndsAt est dépassé, quel que soit ce réglage. TeamId (issue #159) identifie l'Équipe
// propriétaire de la carte dans la vue combinée multi-Équipe : chaque action (Répondre, Annuler…)
// se déroule sur CETTE Équipe précise, jamais une "équipe courante" globale.
public sealed record TrainingCardViewModel(
    Guid TeamId,
    Guid? TrainingId,
    DateTime StartsAt,
    DateTime EndsAt,
    bool Cancelled,
    bool Finished,
    string? Source,
    IReadOnlyList<string> PresentNames,
    IReadOnlyList<string> AbsentNames,
    IReadOnlyList<string> UnknownNames,
    string? MyResponse,
    string? CancellationReason,
    string? Label);

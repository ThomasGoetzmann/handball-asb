namespace HandballAsb.Web.Trainings;

/// <summary>
/// Une carte Entraînement affichée à l'écran — occurrence virtuelle (<see cref="TrainingId"/> nul)
/// ou déjà matérialisée, avec les Réponses agrégées (spec §4, §7.1). Pas un modèle Postgrest :
/// construit par <see cref="TrainingService"/> à partir de plusieurs tables.
/// </summary>
// Source nul pour une occurrence encore virtuelle (jamais manuelle, voir TrainingService.MaterializeAsync) ;
// "manual" ou "auto_slot" une fois matérialisée — pilote l'affichage de "Modifier" (issue #27,
// réservé aux Entraînements manuels).
public sealed record TrainingCardViewModel(
    Guid? TrainingId,
    DateTime StartsAt,
    DateTime EndsAt,
    bool Cancelled,
    string? Source,
    IReadOnlyList<string> PresentNames,
    IReadOnlyList<string> AbsentNames,
    IReadOnlyList<string> UnknownNames,
    string? MyResponse,
    string? CancellationReason);

namespace HandballAsb.Web.Trainings;

/// <summary>
/// Une carte Entraînement affichée à l'écran — occurrence virtuelle (<see cref="TrainingId"/> nul)
/// ou déjà matérialisée, avec les Réponses agrégées (spec §4, §7.1). Pas un modèle Postgrest :
/// construit par <see cref="TrainingService"/> à partir de plusieurs tables.
/// </summary>
public sealed record TrainingCardViewModel(
    Guid? TrainingId,
    DateTime StartsAt,
    DateTime EndsAt,
    bool Cancelled,
    IReadOnlyList<string> PresentNames,
    IReadOnlyList<string> AbsentNames,
    IReadOnlyList<string> UnknownNames,
    string? MyResponse);

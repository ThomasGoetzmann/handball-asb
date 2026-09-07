namespace HandballAsb.Web.Matches;

/// <summary>
/// Une Compétition proposée par le sélecteur de filtre de l'écran Match (issue #160, Variante B
/// actée sur #147), avec l'Équipe qui la porte (une Compétition appartient toujours à exactement une
/// Équipe, CONTEXT.md) — nécessaire pour résoudre la cible du bouton "+ Créer un Match"
/// (<see cref="MatchService.ResolveCreateTargetTeamId"/>) une fois une Compétition précise choisie.
/// Construite à partir des Équipes visibles de <see cref="Trainings.TrainingService.LoadTeamOptionsAsync"/>
/// (même résolution de Rôle par Adhésion que l'Entraînement, #159).
/// </summary>
public sealed record MatchCompetitionOption(Guid CompetitionId, Guid TeamId, string Label);

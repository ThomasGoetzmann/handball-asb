namespace HandballAsb.Web.Trainings;

/// <summary>
/// Levée par <see cref="TrainingService.RespondAsync"/>/<see cref="TrainingService.CancelResponseAsync"/>
/// (et leurs équivalents <c>MatchService</c>) quand l'Utilisateur courant tente de modifier sa
/// propre Réponse sur un Rdv déjà « Terminé » (CONTEXT.md § Terminé, issue #138). Ne concerne que
/// l'auto-déclaration d'un Joueur pour lui-même — aucune autre action Coach/Admin (saisie pour un
/// tiers, édition/annulation/suppression/rétablissement du Rdv) n'est limitée dans le temps.
/// </summary>
public sealed class RdvFinishedException : Exception;

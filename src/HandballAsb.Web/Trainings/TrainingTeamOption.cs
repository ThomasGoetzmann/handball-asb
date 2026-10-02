namespace HandballAsb.Web.Trainings;

/// <summary>
/// Une Équipe proposée par le sélecteur d'Équipe de l'écran Entraînement (issue #159), avec le
/// Rôle de l'Utilisateur courant sur CETTE Équipe précise — jamais une notion globale d'"équipe
/// courante" (décision #146/#147). Construite par <see cref="TrainingService.LoadTeamOptionsAsync"/>
/// à partir des Équipes visibles en RLS (Adhésion active, ou bypass voir_statistiques pour
/// Admin/Responsable) ; CanSeeStats = voir_statistiques sur cette Équipe (écran Statistiques).
/// </summary>
public sealed record TrainingTeamOption(Guid TeamId, string TeamName, bool IsPlayer, bool IsCoachOrAdmin, bool CanSeeStats = false);

namespace HandballAsb.Web.Auth;

/// <summary>
/// Une Équipe proposée par le sélecteur d'Équipe des écrans Entraînement, Match et Statistiques (issue #159), avec le
/// Rôle de l'Utilisateur courant sur CETTE Équipe précise — jamais une notion globale d'"équipe
/// courante" (décision #146/#147). Construite par <see cref="Access.LoadTeamOptionsAsync"/>
/// à partir des Équipes visibles en RLS (Adhésion active, ou bypass voir_statistiques pour
/// Admin/Responsable) ; CanSeeStats = voir_statistiques sur cette Équipe (écran Statistiques).
/// </summary>
public sealed record TeamOption(Guid TeamId, string TeamName, bool IsPlayer, bool IsCoachOrAdmin, bool CanSeeStats = false);

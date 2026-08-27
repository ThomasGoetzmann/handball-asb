namespace HandballAsb.Web.Profile;

/// <summary>
/// Une ligne du tableau des Adhésions actives de l'écran Profil (issue #60) — une Équipe, avec les
/// Rôles qui y sont détenus. Pas un modèle Postgrest : construit par <see cref="ProfileService"/> à
/// partir de plusieurs `membership`.
/// </summary>
public sealed record ProfileMembershipRow(string TeamName, bool IsPlayer, bool IsCoach);

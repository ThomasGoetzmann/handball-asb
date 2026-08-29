namespace HandballAsb.Web.Members;

/// <summary>
/// Une ligne du tableau Gestion d'équipes (issue #75) — un Utilisateur, avec les Rôles qu'il détient
/// sur chaque Équipe existante. Pas un modèle Postgrest : construit par <see cref="MembersService"/>
/// à partir de plusieurs `user`/`membership`.
/// </summary>
public sealed record MemberRow(
    Guid UserId, string DisplayName, bool IsAdmin, bool Blocked, IReadOnlyList<MemberTeamRoleCell> TeamRoles);

/// <summary>Une paire de colonnes (Joueur/Entraîneur) pour une Équipe donnée, dans une <see cref="MemberRow"/>.</summary>
public sealed record MemberTeamRoleCell(Guid TeamId, string TeamName, bool IsPlayer, bool IsCoach);

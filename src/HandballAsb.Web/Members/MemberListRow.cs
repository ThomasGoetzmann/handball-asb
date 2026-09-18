namespace HandballAsb.Web.Members;

/// <summary>
/// Une ligne du tableau de l'écran Membres (issue #180), et de sa fiche d'édition (issue #181) — un
/// Utilisateur, ses Rôles globaux (Bénévole/Responsable/Admin, table `user_role`), ses Rôles par
/// Équipe (Joueur/Entraîneur, table `membership`) et son Blocage. Pas un modèle Postgrest : construit
/// par <see cref="MembersService"/> à partir de plusieurs tables.
/// </summary>
public sealed record MemberListRow(
    Guid UserId,
    string DisplayName,
    bool IsAdmin,
    bool IsManager,
    bool IsVolunteer,
    bool Blocked,
    IReadOnlyList<MemberTeamRoleCell> TeamRoles);

/// <summary>Une paire de colonnes (Joueur/Entraîneur) pour une Équipe donnée, dans une <see cref="MemberListRow"/>.</summary>
public sealed record MemberTeamRoleCell(Guid TeamId, string TeamName, bool IsPlayer, bool IsCoach);

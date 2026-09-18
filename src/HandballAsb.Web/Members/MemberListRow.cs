namespace HandballAsb.Web.Members;

/// <summary>
/// Une ligne du tableau de l'écran Membres (issue #180), et de sa fiche d'édition (issue #181) — un
/// Utilisateur, ses Rôles globaux (Bénévole/Responsable/Admin, table `user_role`), ses Rôles par
/// Équipe (Joueur/Entraîneur, table `membership`) et son Blocage. Pas un modèle Postgrest : construit
/// par <see cref="MembersService"/> à partir de plusieurs tables. Distincte de <see cref="MemberRow"/>
/// (écran Gestion d'équipes existant, `/equipes`) : les deux écrans coexistent jusqu'à la
/// dépréciation du second (#173).
/// </summary>
public sealed record MemberListRow(
    Guid UserId,
    string DisplayName,
    bool IsAdmin,
    bool IsManager,
    bool IsVolunteer,
    bool Blocked,
    IReadOnlyList<MemberTeamRoleCell> TeamRoles);

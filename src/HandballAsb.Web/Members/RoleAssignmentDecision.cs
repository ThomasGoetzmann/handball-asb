namespace HandballAsb.Web.Members;

/// <summary>
/// Action à effectuer sur `membership` suite à une case cochée/décochée de la matrice Gestion d'équipes
/// (issue #75), résultat de <see cref="MembersService.ResolveRoleAssignment"/>. Jamais de nouvelle ligne
/// pour un triplet user_id/team_id/role déjà existant (contrainte unique) : un Rôle retiré est réouvert
/// (<see cref="Reopen"/>), jamais réinséré.
/// </summary>
public closed record RoleAssignmentDecision
{
    /// <summary>La case cochée/décochée reflète déjà l'état en base.</summary>
    public sealed record NoOp : RoleAssignmentDecision;

    /// <summary>Aucune Adhésion (user_id, team_id, role) n'existe encore : à insérer.</summary>
    public sealed record Insert : RoleAssignmentDecision;

    /// <summary>Une Adhésion retirée (end_date renseignée) existe : à réouvrir (end_date = null).</summary>
    public sealed record Reopen(Guid MembershipId) : RoleAssignmentDecision;

    /// <summary>Une Adhésion active existe : à retirer (end_date = aujourd'hui).</summary>
    public sealed record Remove(Guid MembershipId) : RoleAssignmentDecision;
}

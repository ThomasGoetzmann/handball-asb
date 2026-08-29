namespace HandballAsb.Web.Members;

/// <summary>
/// Action à effectuer sur `membership` suite à une case cochée/décochée de la matrice Gestion d'équipes
/// (issue #75). Jamais de nouvelle ligne pour un triplet user_id/team_id/role déjà existant
/// (contrainte unique) : un Rôle retiré est réouvert (<see cref="Reopen"/>), jamais réinséré.
/// </summary>
public enum RoleAssignmentAction
{
    /// <summary>La case cochée/décochée reflète déjà l'état en base.</summary>
    NoOp,

    /// <summary>Aucune Adhésion (user_id, team_id, role) n'existe encore : à insérer.</summary>
    Insert,

    /// <summary>Une Adhésion retirée (end_date renseignée) existe : à réouvrir (end_date = null).</summary>
    Reopen,

    /// <summary>Une Adhésion active existe : à retirer (end_date = aujourd'hui).</summary>
    Remove,
}

/// <summary>Résultat de <see cref="MembersService.ResolveRoleAssignment"/> — l'action à effectuer, et sur quelle ligne le cas échéant.</summary>
public readonly record struct RoleAssignmentDecision(RoleAssignmentAction Action, Guid? MembershipId);

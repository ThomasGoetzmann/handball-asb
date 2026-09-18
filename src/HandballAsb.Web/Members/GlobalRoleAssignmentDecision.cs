namespace HandballAsb.Web.Members;

/// <summary>
/// Action à effectuer sur `user_role` suite à une puce Rôle global (Bénévole/Responsable) cochée/
/// décochée sur le parcours Inscrire ou la fiche Membre (issue #181). Contrairement à `membership`
/// (voir <see cref="RoleAssignmentAction"/>), pas de notion de réouverture : `user_role` n'a pas de
/// end_date, une ligne existe ou non.
/// </summary>
public enum GlobalRoleAssignmentAction
{
    /// <summary>La puce cochée/décochée reflète déjà l'état en base.</summary>
    NoOp,

    /// <summary>Aucune ligne (user_id, role_id) n'existe encore : à insérer.</summary>
    Insert,

    /// <summary>Une ligne existe : à supprimer.</summary>
    Delete,
}

/// <summary>Résultat de <see cref="MembersService.ResolveGlobalRoleAssignment"/> — l'action à effectuer, et sur quelle ligne le cas échéant.</summary>
public readonly record struct GlobalRoleAssignmentDecision(GlobalRoleAssignmentAction Action, Guid? UserRoleId);

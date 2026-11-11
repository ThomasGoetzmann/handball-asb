namespace HandballAsb.Web.Members;

/// <summary>
/// Action à effectuer sur `user_role` suite à une puce Rôle global (Bénévole/Responsable) cochée/
/// décochée sur le parcours Inscrire ou la fiche Membre (issue #181), résultat de
/// <see cref="MembersService.ResolveGlobalRoleAssignment"/>. Contrairement à `membership`
/// (voir <see cref="RoleAssignmentDecision"/>), pas de notion de réouverture : `user_role` n'a pas de
/// end_date, une ligne existe ou non.
/// </summary>
public closed record GlobalRoleAssignmentDecision
{
    /// <summary>La puce cochée/décochée reflète déjà l'état en base.</summary>
    public sealed record NoOp : GlobalRoleAssignmentDecision;

    /// <summary>Aucune ligne (user_id, role_id) n'existe encore : à insérer.</summary>
    public sealed record Insert : GlobalRoleAssignmentDecision;

    /// <summary>Une ligne existe : à supprimer.</summary>
    public sealed record Delete(Guid UserRoleId) : GlobalRoleAssignmentDecision;
}

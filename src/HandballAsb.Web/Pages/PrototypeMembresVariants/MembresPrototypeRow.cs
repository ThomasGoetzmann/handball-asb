using HandballAsb.Web.Members;

namespace HandballAsb.Web.Pages.PrototypeMembresVariants;

/// <summary>
/// PROTOTYPE JETABLE (issue #176) — <see cref="MemberRow"/> augmenté des Rôles globaux Bénévole/Responsable,
/// pas encore portés par <see cref="MembersService"/> (seul Admin l'est aujourd'hui). Assignés ici de façon
/// déterministe (pas aléatoire, stable entre deux rendus) à partir de l'octet de poids fort du <see cref="Guid"/>,
/// uniquement pour donner aux variantes des badges à afficher — aucune valeur réelle en base.
/// </summary>
public sealed record MembresPrototypeRow(
    Guid UserId, string DisplayName, bool IsAdmin, bool IsManager, bool IsVolunteer,
    IReadOnlyList<MemberTeamRoleCell> TeamRoles)
{
    public static IReadOnlyList<MembresPrototypeRow> FromMemberRows(IReadOnlyList<MemberRow> members) =>
        members.Select(m =>
        {
            var bucket = m.IsAdmin ? -1 : m.UserId.ToByteArray()[0] % 5;
            return new MembresPrototypeRow(
                m.UserId, m.DisplayName, m.IsAdmin,
                IsManager: bucket == 0,
                IsVolunteer: bucket is 1 or 2,
                m.TeamRoles);
        })
        .ToList();
}

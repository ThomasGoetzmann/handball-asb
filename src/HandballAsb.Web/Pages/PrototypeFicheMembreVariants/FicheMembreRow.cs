using HandballAsb.Web.Members;

namespace HandballAsb.Web.Pages.PrototypeFicheMembreVariants;

/// <summary>
/// PROTOTYPE JETABLE (issue #177) — <see cref="MemberRow"/> augmenté des Rôles globaux
/// Bénévole/Responsable, pas encore portés par <see cref="MembersService"/> (seul Admin l'est
/// aujourd'hui). Même trick que MembresPrototypeRow sur research/prototype-membres-176 (assignation
/// déterministe à partir de l'octet de poids fort du <see cref="Guid"/>, pas aléatoire, stable
/// entre deux rendus) : aucune valeur réelle en base, juste de quoi juger l'agencement des badges.
/// </summary>
public sealed record FicheMembreRow(
    Guid UserId, string DisplayName, bool IsAdmin, bool Blocked,
    bool IsManager, bool IsVolunteer, IReadOnlyList<MemberTeamRoleCell> TeamRoles)
{
    public static FicheMembreRow FromMemberRow(MemberRow member)
    {
        var bucket = member.IsAdmin ? -1 : member.UserId.ToByteArray()[0] % 5;
        return new FicheMembreRow(
            member.UserId, member.DisplayName, member.IsAdmin, member.Blocked,
            IsManager: bucket == 0, IsVolunteer: bucket is 1 or 2, member.TeamRoles);
    }
}

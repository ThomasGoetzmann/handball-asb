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
    /// <summary>Id fixe de la ligne fictive ajoutée par <see cref="FromMemberRows"/>, pour que
    /// Pages/PrototypeMembresFiche.razor puisse la reconnaître (elle n'existe pas dans `user`).</summary>
    public static readonly Guid FakeCumulUserId = Guid.Parse("00000000-0000-0000-0000-00000000fa4e");

    public static IReadOnlyList<MembresPrototypeRow> FromMemberRows(IReadOnlyList<MemberRow> members)
    {
        var rows = members.Select(m =>
        {
            var bucket = m.IsAdmin ? -1 : m.UserId.ToByteArray()[0] % 5;
            return new MembresPrototypeRow(
                m.UserId, m.DisplayName, m.IsAdmin,
                IsManager: bucket == 0,
                IsVolunteer: bucket is 1 or 2,
                m.TeamRoles);
        })
        .ToList();

        // Ligne fictive demandée par Thomas (pas en base) : cumul Bénévole + Responsable, Joueur sur
        // SM, Entraîneur sur -13 — pour juger l'agencement de deux badges de Rôle global à la fois.
        // Modèle des Équipes emprunté à un Membre réel (toujours la liste complète et dans le même
        // ordre que MembersService.BuildMemberRows) pour garder les colonnes alignées avec les autres lignes.
        var teamTemplate = members.FirstOrDefault()?.TeamRoles;
        if (teamTemplate is { Count: > 0 })
        {
            var fakeTeamRoles = teamTemplate
                .Select(t => new MemberTeamRoleCell(t.TeamId, t.TeamName, IsPlayer: t.TeamName == "SM", IsCoach: t.TeamName == "-13"))
                .ToList();
            rows.Add(new MembresPrototypeRow(
                FakeCumulUserId, "Camille Test (fictif)", IsAdmin: false, IsManager: true, IsVolunteer: true, fakeTeamRoles));
        }

        return rows;
    }
}

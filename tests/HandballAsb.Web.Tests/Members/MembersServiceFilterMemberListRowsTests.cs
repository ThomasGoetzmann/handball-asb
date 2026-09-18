using HandballAsb.Web.Members;

namespace HandballAsb.Web.Tests.Members;

/// <summary>
/// Tests unitaires de <c>MembersService.FilterMemberListRows</c> (issue #180 : recherche par nom +
/// filtre Équipe de l'écran Membres) — pure, aucun accès Supabase.
/// </summary>
public class MembersServiceFilterMemberListRowsTests
{
    private static readonly Guid TeamId = Guid.NewGuid();
    private static readonly MemberTeamRoleCell PlayerOnTeam = new(TeamId, "SM", IsPlayer: true, IsCoach: false);
    private static readonly MemberTeamRoleCell NoRoleOnTeam = new(TeamId, "SM", IsPlayer: false, IsCoach: false);

    private static MemberListRow Row(string displayName, MemberTeamRoleCell teamRole) =>
        new(Guid.NewGuid(), displayName, IsAdmin: false, IsManager: false, IsVolunteer: false, Blocked: false, [teamRole]);

    [Fact]
    public void RechercheVideEtFiltreToutesLesEquipesGardeToutesLesLignes()
    {
        // Arrange
        var rows = new[] { Row("Jojo", PlayerOnTeam), Row("Zoé", NoRoleOnTeam) };

        // Act
        var filtered = MembersService.FilterMemberListRows(rows, search: "", MemberTeamFilter.All);

        // Assert
        Assert.Equal(["Jojo", "Zoé"], filtered.Select(r => r.DisplayName));
    }

    [Fact]
    public void RechercheParNomEstInsensibleALaCasseEtAuxAccents()
    {
        // Arrange
        var rows = new[] { Row("Élodie", PlayerOnTeam), Row("Zoé", NoRoleOnTeam) };

        // Act
        var filtered = MembersService.FilterMemberListRows(rows, search: "elodie", MemberTeamFilter.All);

        // Assert
        Assert.Equal(["Élodie"], filtered.Select(r => r.DisplayName));
    }

    [Fact]
    public void FiltreBenevolesNeGardeQueLesLignesSansAucunRoleParEquipe()
    {
        // Arrange
        var rows = new[] { Row("Jojo", PlayerOnTeam), Row("Zoé", NoRoleOnTeam) };

        // Act
        var filtered = MembersService.FilterMemberListRows(rows, search: "", MemberTeamFilter.Unassigned);

        // Assert
        Assert.Equal(["Zoé"], filtered.Select(r => r.DisplayName));
    }

    [Fact]
    public void FiltreParEquipeNeGardeQueLesJoueursOuEntraineursDeCetteEquipe()
    {
        // Arrange
        var otherTeamId = Guid.NewGuid();
        var rows = new[]
        {
            Row("Jojo", PlayerOnTeam),
            Row("Zoé", new MemberTeamRoleCell(otherTeamId, "SF", IsPlayer: true, IsCoach: false)),
        };

        // Act
        var filtered = MembersService.FilterMemberListRows(rows, search: "", MemberTeamFilter.ForTeam(TeamId));

        // Assert
        Assert.Equal(["Jojo"], filtered.Select(r => r.DisplayName));
    }

    [Fact]
    public void RechercheEtFiltreEquipeSeCombinentEnEt()
    {
        // Arrange
        var rows = new[] { Row("Jojo", PlayerOnTeam), Row("Jo Bis", NoRoleOnTeam) };

        // Act : "jo" matche les deux noms, mais seul "Jojo" est Joueur/Entraîneur de l'Équipe.
        var filtered = MembersService.FilterMemberListRows(rows, search: "jo", MemberTeamFilter.ForTeam(TeamId));

        // Assert
        Assert.Equal(["Jojo"], filtered.Select(r => r.DisplayName));
    }
}

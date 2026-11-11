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

    private static MemberListRow Row(
        string displayName,
        MemberTeamRoleCell teamRole,
        bool isVolunteer = false,
        bool isManager = false,
        bool isAdmin = false) =>
        new(Guid.NewGuid(), displayName, IsAdmin: isAdmin, IsManager: isManager, IsVolunteer: isVolunteer, Blocked: false, [teamRole]);

    [Fact]
    public void RechercheVideEtFiltreToutesLesEquipesGardeToutesLesLignes()
    {
        // Arrange
        var rows = new[] { Row("Jojo", PlayerOnTeam), Row("Zoé", NoRoleOnTeam) };

        // Act
        var filtered = MembersService.FilterMemberListRows(rows, search: "", new MemberTeamFilter.All());

        // Assert
        Assert.Equal(["Jojo", "Zoé"], filtered.Select(r => r.DisplayName));
    }

    [Fact]
    public void RechercheParNomEstInsensibleALaCasseEtAuxAccents()
    {
        // Arrange
        var rows = new[] { Row("Élodie", PlayerOnTeam), Row("Zoé", NoRoleOnTeam) };

        // Act
        var filtered = MembersService.FilterMemberListRows(rows, search: "elodie", new MemberTeamFilter.All());

        // Assert
        Assert.Equal(["Élodie"], filtered.Select(r => r.DisplayName));
    }

    [Fact]
    public void FiltreBenevolesGardeTousLesBenevolesMemeAvecUnRoleEquipe()
    {
        // Arrange : Jojo est Bénévole ET Joueur sur l'Équipe (Rôles club/équipe cumulables, voir
        // CONTEXT.md) — Zoé n'est ni Bénévole ni rattachée à l'Équipe, donc absente du filtre.
        var rows = new[]
        {
            Row("Jojo", PlayerOnTeam, isVolunteer: true),
            Row("Zoé", NoRoleOnTeam, isVolunteer: false),
            Row("Awa", NoRoleOnTeam, isVolunteer: true),
        };

        // Act
        var filtered = MembersService.FilterMemberListRows(rows, search: "", new MemberTeamFilter.Unassigned());

        // Assert
        Assert.Equal(["Jojo", "Awa"], filtered.Select(r => r.DisplayName));
    }

    [Fact]
    public void FiltreBenevolesGardeAussiLesResponsablesEtLesAdmins()
    {
        // Arrange : Responsable et Admin sont des Rôles globaux au Club au même titre que Bénévole
        // (voir CONTEXT.md) — l'entrée "Bénévoles" du filtre les regroupe tous les trois.
        var rows = new[]
        {
            Row("Awa", NoRoleOnTeam, isVolunteer: true),
            Row("Marc", NoRoleOnTeam, isManager: true),
            Row("Léa", NoRoleOnTeam, isAdmin: true),
            Row("Zoé", NoRoleOnTeam),
        };

        // Act
        var filtered = MembersService.FilterMemberListRows(rows, search: "", new MemberTeamFilter.Unassigned());

        // Assert
        Assert.Equal(["Awa", "Marc", "Léa"], filtered.Select(r => r.DisplayName));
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
        var filtered = MembersService.FilterMemberListRows(rows, search: "", new MemberTeamFilter.Team(TeamId));

        // Assert
        Assert.Equal(["Jojo"], filtered.Select(r => r.DisplayName));
    }

    [Fact]
    public void RechercheEtFiltreEquipeSeCombinentEnEt()
    {
        // Arrange
        var rows = new[] { Row("Jojo", PlayerOnTeam), Row("Jo Bis", NoRoleOnTeam) };

        // Act : "jo" matche les deux noms, mais seul "Jojo" est Joueur/Entraîneur de l'Équipe.
        var filtered = MembersService.FilterMemberListRows(rows, search: "jo", new MemberTeamFilter.Team(TeamId));

        // Assert
        Assert.Equal(["Jojo"], filtered.Select(r => r.DisplayName));
    }

    [Fact]
    public void FiltreEquipeGardeLesMembresDeCetteEquipeMemeSiLaLigneEnPorteDAutres()
    {
        // Arrange : Jojo est Joueur de SM et sans rôle ailleurs ; Zoé n'est sur aucune Équipe.
        var autre = Guid.NewGuid();
        var jojo = new MemberListRow(
            Guid.NewGuid(), "Jojo", IsAdmin: false, IsManager: false, IsVolunteer: false, Blocked: false,
            [PlayerOnTeam, new MemberTeamRoleCell(autre, "-11", IsPlayer: false, IsCoach: false)]);
        var rows = new[] { jojo, Row("Zoé", NoRoleOnTeam) };

        // Act
        var filtered = MembersService.FilterMemberListRows(rows, search: "", new MemberTeamFilter.Team(TeamId));

        // Assert
        Assert.Equal(["Jojo"], filtered.Select(r => r.DisplayName));
    }
}

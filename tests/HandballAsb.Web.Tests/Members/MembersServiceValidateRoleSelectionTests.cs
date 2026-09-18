using HandballAsb.Web.Members;

namespace HandballAsb.Web.Tests.Members;

/// <summary>
/// Tests unitaires de <c>MembersService.ValidateRoleSelection</c> (validation groupée à la
/// soumission, parcours Inscrire et fiche Membre, résolutions #175/#177/issue #181) — pure,
/// aucun accès Supabase, donc testable directement. Ne couvre que la sélection Rôle/Équipe ; email
/// et nom affiché restent des champs requis simples, vérifiés directement dans le composant.
/// </summary>
public class MembersServiceValidateRoleSelectionTests
{
    [Fact]
    public void AucunRoleCocheProduitUneErreur()
    {
        // Act
        var errors = MembersService.ValidateRoleSelection(
            isPlayer: false, isCoach: false, isManager: false, isVolunteer: false,
            playerTeamCount: 0, coachTeamCount: 0);

        // Assert
        Assert.Contains("Coche au moins un Rôle.", errors);
    }

    [Fact]
    public void JoueurCocheSansAucuneEquipeProduitUneErreur()
    {
        // Act
        var errors = MembersService.ValidateRoleSelection(
            isPlayer: true, isCoach: false, isManager: false, isVolunteer: false,
            playerTeamCount: 0, coachTeamCount: 0);

        // Assert
        Assert.Contains("Coche au moins une Équipe pour Joueur ou Entraîneur.", errors);
    }

    [Fact]
    public void EntraineurCocheAvecAuMoinsUneEquipeNeProduitAucuneErreur()
    {
        // Act
        var errors = MembersService.ValidateRoleSelection(
            isPlayer: false, isCoach: true, isManager: false, isVolunteer: false,
            playerTeamCount: 0, coachTeamCount: 1);

        // Assert
        Assert.Empty(errors);
    }

    [Fact]
    public void ResponsableSeulSansEquipeNeProduitAucuneErreur()
    {
        // Arrange : Bénévole/Responsable sont scopés Club, jamais d'Équipe à cocher (CONTEXT.md).

        // Act
        var errors = MembersService.ValidateRoleSelection(
            isPlayer: false, isCoach: false, isManager: true, isVolunteer: false,
            playerTeamCount: 0, coachTeamCount: 0);

        // Assert
        Assert.Empty(errors);
    }
}

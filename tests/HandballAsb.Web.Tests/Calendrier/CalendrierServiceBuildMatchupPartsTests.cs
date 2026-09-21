using HandballAsb.Web.Calendrier;

namespace HandballAsb.Web.Tests.Calendrier;

/// <summary>
/// Tests unitaires de <c>CalendrierService.BuildMatchupParts</c> (issues #190/#194) : décomposition
/// "[Équipe-Compétition]" / "Adversaire", ordre Domicile/Extérieur (l'Équipe du Club en premier par
/// défaut si indéterminé). Pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class CalendrierServiceBuildMatchupPartsTests
{
    private static CalendrierMatchRow Match(bool? isHome, string? opponent = "FC Adversaire") => new(
        MatchId: Guid.NewGuid(),
        StartsAt: null,
        EstimatedWindowStart: null,
        EstimatedWindowEnd: null,
        TeamName: "SM",
        CompetitionLabel: "SM1",
        Opponent: opponent,
        IsHome: isHome,
        Cancelled: false);

    [Fact]
    public void Domicile_EquipeDuClubEnPremier()
    {
        // Arrange
        var match = Match(isHome: true);

        // Act
        var parts = CalendrierService.BuildMatchupParts(match);

        // Assert
        Assert.True(parts.ClubFirst);
    }

    [Fact]
    public void Exterieur_AdversaireEnPremier()
    {
        // Arrange
        var match = Match(isHome: false);

        // Act
        var parts = CalendrierService.BuildMatchupParts(match);

        // Assert
        Assert.False(parts.ClubFirst);
    }

    [Fact]
    public void DomicileExterieurIndetermine_EquipeDuClubEnPremier()
    {
        // Arrange
        var match = Match(isHome: null);

        // Act
        var parts = CalendrierService.BuildMatchupParts(match);

        // Assert
        Assert.True(parts.ClubFirst);
    }

    [Fact]
    public void ClubLabel_ConcateneEquipeEtCompetition()
    {
        // Arrange
        var match = Match(isHome: true);

        // Act
        var parts = CalendrierService.BuildMatchupParts(match);

        // Assert
        Assert.Equal("SM1", parts.ClubLabel);
    }

    [Fact]
    public void CompetitionIdentiqueALEquipe_ClubLabelNAffichePasLeDoublon()
    {
        // Arrange
        var match = Match(isHome: true) with { TeamName = "-11", CompetitionLabel = "-11" };

        // Act
        var parts = CalendrierService.BuildMatchupParts(match);

        // Assert
        Assert.Equal("-11", parts.ClubLabel);
    }

    [Fact]
    public void CompetitionSansPrefixeCommunAvecLEquipe_ClubLabelConcateneLesDeux()
    {
        // Arrange
        var match = Match(isHome: true) with { TeamName = "SM", CompetitionLabel = "CdM" };

        // Act
        var parts = CalendrierService.BuildMatchupParts(match);

        // Assert
        Assert.Equal("SM-CdM", parts.ClubLabel);
    }

    [Fact]
    public void AdversaireInconnu_AfficheAdversaireAConfirmer()
    {
        // Arrange
        var match = Match(isHome: true, opponent: null);

        // Act
        var parts = CalendrierService.BuildMatchupParts(match);

        // Assert
        Assert.Equal("Adversaire à confirmer", parts.Opponent);
    }
}

using HandballAsb.Web.Calendrier;

namespace HandballAsb.Web.Tests.Calendrier;

/// <summary>
/// Tests unitaires de <c>CalendrierService.FormatMatchup</c> (issue #190) : ligne "[Équipe-Compétition]
/// vs Adversaire" (inversée à l'extérieur), l'Équipe du Club affichée à gauche par défaut si
/// domicile/extérieur indéterminé. Pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class CalendrierServiceFormatMatchupTests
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
    public void Domicile_EquipeDuClubAGauche()
    {
        // Arrange
        var match = Match(isHome: true);

        // Act
        var line = CalendrierService.FormatMatchup(match);

        // Assert
        Assert.Equal("SM-SM1 vs FC Adversaire", line);
    }

    [Fact]
    public void Exterieur_EquipeDuClubADroite()
    {
        // Arrange
        var match = Match(isHome: false);

        // Act
        var line = CalendrierService.FormatMatchup(match);

        // Assert
        Assert.Equal("FC Adversaire vs SM-SM1", line);
    }

    [Fact]
    public void DomicileExterieurIndetermine_EquipeDuClubAGauche()
    {
        // Arrange
        var match = Match(isHome: null);

        // Act
        var line = CalendrierService.FormatMatchup(match);

        // Assert
        Assert.Equal("SM-SM1 vs FC Adversaire", line);
    }

    [Fact]
    public void AdversaireInconnu_AfficheAdversaireAConfirmer()
    {
        // Arrange
        var match = Match(isHome: true, opponent: null);

        // Act
        var line = CalendrierService.FormatMatchup(match);

        // Assert
        Assert.Equal("SM-SM1 vs Adversaire à confirmer", line);
    }
}

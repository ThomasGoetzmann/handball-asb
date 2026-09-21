using HandballAsb.Web.Calendrier;

namespace HandballAsb.Web.Tests.Calendrier;

/// <summary>
/// Tests unitaires de <c>CalendrierService.FormatMatchupLine</c> (issue #199) : équivalent texte du
/// rendu HTML de <see cref="Components.Calendrier.MatchupLine"/>, pour le texte copié dans le
/// presse-papier. Pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class CalendrierServiceFormatMatchupLineTests
{
    [Fact]
    public void ClubEnPremier_ClubPuisAdversaire()
    {
        // Arrange
        var parts = new MatchupParts("SM1", "FC Adversaire", ClubFirst: true);

        // Act
        var line = CalendrierService.FormatMatchupLine(parts);

        // Assert
        Assert.Equal("SM1 vs FC Adversaire", line);
    }

    [Fact]
    public void AdversaireEnPremier_AdversairePuisClub()
    {
        // Arrange
        var parts = new MatchupParts("SM1", "FC Adversaire", ClubFirst: false);

        // Act
        var line = CalendrierService.FormatMatchupLine(parts);

        // Assert
        Assert.Equal("FC Adversaire vs SM1", line);
    }
}

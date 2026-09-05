using HandballAsb.Web.Matches;

namespace HandballAsb.Web.Tests.Matches;

/// <summary>
/// Tests unitaires de <c>MatchService.BuildSelectionCopyText</c> (variante C retenue, issue #90) —
/// pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class MatchServiceBuildSelectionCopyTextTests
{
    private static readonly DateTime StartsAtParis = new(2026, 9, 13, 15, 0, 0);

    [Fact]
    public void ComposeEnTeteAdversaireDateHeureLieuPuisListeNumeroteeDesSelectionnes()
    {
        // Arrange

        // Act
        var text = MatchService.BuildSelectionCopyText(
            "US Haguenau", StartsAtParis, "Complexe sportif, Betschdorf", ["Alice", "Bob"]);

        // Assert
        Assert.Equal(
            "Sélection – Match vs US Haguenau\n"
            + "Dimanche 13 Septembre, 15h00\n"
            + "Complexe sportif, Betschdorf\n"
            + "\n"
            + "1. Alice\n"
            + "2. Bob",
            text);
    }

    [Fact]
    public void RetombeSurAdversaireAConfirmerQuandOpposantInconnu()
    {
        // Arrange

        // Act
        var text = MatchService.BuildSelectionCopyText(null, StartsAtParis, "Betschdorf", ["Alice"]);

        // Assert
        Assert.StartsWith("Sélection – Match vs Adversaire à confirmer\n", text);
    }

    [Fact]
    public void OmetLaLigneLieuQuandAbsente()
    {
        // Arrange

        // Act
        var text = MatchService.BuildSelectionCopyText("US Haguenau", StartsAtParis, null, ["Alice"]);

        // Assert
        Assert.Equal(
            "Sélection – Match vs US Haguenau\n"
            + "Dimanche 13 Septembre, 15h00\n"
            + "\n"
            + "1. Alice",
            text);
    }
}

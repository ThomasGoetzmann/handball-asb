using AngleSharp.Dom;
using Bunit;
using HandballAsb.Web.Auth;
using HandballAsb.Web.Pages;

namespace HandballAsb.Web.Tests.Ui;

/// <summary>
/// Page Préférences : horizon des Matchs, style Classique/Moderne/Noël et page d'accueil par défaut.
/// « Recharger » revient ici à afficher une nouvelle instance sur le même stockage de l'appareil.
/// </summary>
public sealed class PreferencesPageTests : ComponentTestContext
{
    public PreferencesPageTests()
    {
        SignIn(hasMembership: true, Permissions.RenseignerPresence);
    }

    [Fact]
    public void HorizonParDefaut_EstUnMois()
    {
        // Act
        var cut = Render<Preferences>();

        // Assert
        Assert.True(IsActive(OptionButton(cut, "1 mois")));
    }

    [Fact]
    public void ChoisirUnHorizon_LeMarqueActifEtGardeLePanneauOuvert()
    {
        // Arrange : le panneau ne se ferme que via ← Retour (spec #57).
        var cut = Render<Preferences>();

        // Act
        OptionButton(cut, "3 mois").Click();

        // Assert
        Assert.Multiple(
            () => Assert.NotNull(cut.Find(".preferences-panel")),
            () => Assert.True(IsActive(OptionButton(cut, "3 mois"))));
    }

    [Fact]
    public void HorizonChoisi_EstRetenuAuProchainAffichage()
    {
        // Arrange
        OptionButton(Render<Preferences>(), "3 mois").Click();

        // Act
        var cut = Render<Preferences>();

        // Assert
        Assert.True(IsActive(OptionButton(cut, "3 mois")));
    }

    [Fact]
    public void PageDAccueilParDefaut_EstEntrainement()
    {
        // Act
        var cut = Render<Preferences>();

        // Assert
        Assert.True(IsActive(OptionButton(cut, "Entraînement")));
    }

    [Fact]
    public void ChoisirMatchCommePageDAccueil_EstRetenuAuProchainAffichage()
    {
        // Arrange
        OptionButton(Render<Preferences>(), "Match").Click();

        // Act
        var cut = Render<Preferences>();

        // Assert
        Assert.True(IsActive(OptionButton(cut, "Match")));
    }

    [Fact]
    public void StyleParDefaut_EstNoel()
    {
        // Act
        var cut = Render<Preferences>();

        // Assert
        Assert.True(IsActive(OptionButton(cut, "Noël")));
    }

    [Fact]
    public void ChoisirClassique_BasculeLesFeuillesDeStyleEtEstRetenu()
    {
        // Arrange
        OptionButton(Render<Preferences>(), "Classique").Click();

        // Act
        var cut = Render<Preferences>();

        // Assert
        Assert.Multiple(
            () => Assert.True(IsActive(OptionButton(cut, "Classique"))),
            () => Assert.Contains(JSInterop.Invocations["applyAppStyle"], invocation => Equals(invocation.Arguments[0], "rectangulaire")));
    }

    [Fact]
    public void ChoisirArrondi_BasculeLesFeuillesDeStyleEtEstRetenu()
    {
        // Arrange
        OptionButton(Render<Preferences>(), "Moderne").Click();

        // Act
        var cut = Render<Preferences>();

        // Assert
        Assert.Multiple(
            () => Assert.True(IsActive(OptionButton(cut, "Moderne"))),
            () => Assert.Contains(JSInterop.Invocations["applyAppStyle"], invocation => Equals(invocation.Arguments[0], "arrondi")));
    }

    [Fact]
    public void ChoisirNoel_BasculeLesFeuillesDeStyleEtEstRetenu()
    {
        // Arrange
        OptionButton(Render<Preferences>(), "Noël").Click();

        // Act
        var cut = Render<Preferences>();

        // Assert
        Assert.Multiple(
            () => Assert.True(IsActive(OptionButton(cut, "Noël"))),
            () => Assert.Contains(JSInterop.Invocations["applyAppStyle"], invocation => Equals(invocation.Arguments[0], "noel")));
    }

    [Fact]
    public void ChoisirNouvelAn_BasculeLesFeuillesDeStyleEtEstRetenu()
    {
        // Arrange
        OptionButton(Render<Preferences>(), "Nouvel An").Click();

        // Act
        var cut = Render<Preferences>();

        // Assert
        Assert.Multiple(
            () => Assert.True(IsActive(OptionButton(cut, "Nouvel An"))),
            () => Assert.Contains(JSInterop.Invocations["applyAppStyle"], invocation => Equals(invocation.Arguments[0], "nouvelan")));
    }

    // Libellé exact, coche « ✓ » de l'option active retirée.
    private static IElement OptionButton(IRenderedComponent<Preferences> cut, string label) =>
        cut.FindAll(".preferences-options button").Single(button => button.TextContent.Trim().TrimStart('✓').Trim() == label);

    private static bool IsActive(IElement button) => button.ClassList.Contains("active");
}

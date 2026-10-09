using Bunit;
using HandballAsb.Web.Auth;
using HandballAsb.Web.Layout;
using Microsoft.AspNetCore.Components;

namespace HandballAsb.Web.Tests.Ui;

/// <summary>
/// Menu ⚙, barre d'onglets et marque du club d'AppLayout.
/// Le menu ne fait que masquer : les règles d'accès elles-mêmes sont testées en pgTAP.
/// </summary>
public sealed class AppLayoutTests : ComponentTestContext
{
    private static readonly string[] CommonMenuItems = ["Préférences", "À propos", "Se déconnecter"];

    [Fact]
    public void MenuReglages_Joueur_NeVoitQueLesEntreesCommunes()
    {
        // Arrange
        SignIn(hasMembership: true, Permissions.RenseignerPresence);
        var cut = RenderLayout("/entrainements");

        // Act
        var items = OpenSettingsMenu(cut);

        // Assert
        Assert.Equal(CommonMenuItems, items);
    }

    [Fact]
    public void MenuReglages_Entraineur_VoitStatistiquesEtAnnulationSansMembresNiAdministration()
    {
        // Arrange : l'Entraîneur a perdu gerer_utilisateurs (issue #179).
        SignIn(hasMembership: true, Permissions.GererRdv, Permissions.RenseignerPresence);
        var cut = RenderLayout("/entrainements");

        // Act
        var items = OpenSettingsMenu(cut);

        // Assert
        Assert.Equal(["Statistiques", "Annuler des Entraînements", .. CommonMenuItems], items);
    }

    [Fact]
    public void MenuReglages_Admin_VoitToutesLesEntrees()
    {
        // Arrange
        SignIn(
            hasMembership: false,
            Permissions.GererRdv, Permissions.GererUtilisateurs, Permissions.DeclencherScraper, Permissions.VoirStatistiques);
        var cut = RenderLayout("/entrainements");

        // Act
        var items = OpenSettingsMenu(cut);

        // Assert
        Assert.Equal(["Statistiques", "Annuler des Entraînements", "Membres", "Administration", .. CommonMenuItems], items);
    }

    [Fact]
    public void SansAucuneEquipe_LaBarreDOngletsNeProposeQueCalendrier()
    {
        // Arrange : Bénévole pur, sans Adhésion ni voir_statistiques (issue #191).
        SignIn(hasMembership: false);

        // Act
        var cut = RenderLayout("/calendrier");

        // Assert
        Assert.Equal(["Calendrier"], TabLabels(cut));
    }

    [Fact]
    public void AvecUneEquipe_LaBarreDOngletsProposeLesTroisOnglets()
    {
        // Arrange
        SignIn(hasMembership: true, Permissions.RenseignerPresence);

        // Act
        var cut = RenderLayout("/entrainements");

        // Assert
        Assert.Equal(["Entraînement", "Match", "Calendrier"], TabLabels(cut));
    }

    [Fact]
    public void MarqueDuClub_EstUnLienVersLAccueil()
    {
        // Arrange
        SignIn(hasMembership: true, Permissions.RenseignerPresence);

        // Act
        var brand = RenderLayout("/profil").Find("a.brand-inline");

        // Assert
        Assert.Multiple(
            () => Assert.Equal("/", brand.GetAttribute("href")),
            () => Assert.Equal("Retour à l'accueil", brand.GetAttribute("title")));
    }

    [Fact]
    public void NomDeLUtilisateur_EstUnLienVersLeProfil()
    {
        // Arrange : jamais réservé Entraîneur/Admin (issue #79).
        SignIn(hasMembership: true, Permissions.RenseignerPresence);

        // Act
        var userName = RenderLayout("/entrainements").Find("a.user-name");

        // Assert
        Assert.Equal("/profil", userName.GetAttribute("href"));
    }

    private IRenderedComponent<AppLayout> RenderLayout(string path)
    {
        Navigation.NavigateTo(path);
        return Render<AppLayout>(parameters => parameters
            .Add(layout => layout.Body, (RenderFragment)(builder => builder.AddContent(0, "contenu de page"))));
    }

    private static string[] OpenSettingsMenu(IRenderedComponent<AppLayout> cut)
    {
        cut.Find("button.gear-button").Click();
        return cut.FindAll(".settings-menu button").Select(button => button.TextContent.Trim()).ToArray();
    }

    private static string[] TabLabels(IRenderedComponent<AppLayout> cut) =>
        cut.FindAll(".tab-bar a").Select(tab => tab.TextContent.Trim()).ToArray();
}

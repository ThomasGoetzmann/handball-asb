using Microsoft.Playwright;
using static HandballAsb.Web.PlaywrightTests.UiSteps;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// Sélecteurs d'Équipe (Entraînement, issue #159) et de Compétition (Match, issue #160) pour un
/// Utilisateur multi-Adhésions — compte fixture `admin.local@yopmail.com` (Admin, gerer_adhesions
/// global) pour créer un Entraîneur jetable sur deux Équipes (-11 et -13, une seule Compétition
/// chacune, migration `seed_teams_competitions`), jamais réutilisées par les autres tests fixtures
/// mono-Équipe — supprimé en fin de test (`delete-user`, cascade sur les Adhésions).
/// </summary>
[Collection(BackendFixtureCollection.Name)]
public sealed class MultiTeamCoachTests(TrainingScreenFixture fixture)
{
    private const string AdminEmail = "admin.local@yopmail.com";
    private const string TeamA = "-11";
    private const string TeamB = "-13";

    [Fact]
    public async Task EntraineurSurDeuxEquipes_VoitTousParDefaut_EtDoitChoisirPourCreer()
    {
        // Arrange
        var adminPage = await fixture.LoginAsync(AdminEmail);
        var email = $"multi-{Guid.NewGuid():N}@example.com";
        Guid? userId = null;
        try
        {
            userId = await InscrireAsync(fixture, adminPage, email, $"Recrue Multi {Guid.NewGuid():N}", "Entraîneur", TeamA, TeamB);
            var page = await fixture.LoginAsync(email);
            try
            {
                // Act : écran Entraînement, filtre par Équipe.
                await OpenTabAsync(page, "Entraînement", "entrainements");

                // Assert : jamais de repli sur une seule Équipe implicite dès qu'il y en a plusieurs
                // (voir TrainingService.ResolveCreateTargetTeamId).
                await AssertTousSelectedAndCreateHiddenAsync(page, ".team-selector button");

                // Act
                await Chip(page, ".team-selector button", TeamA).ClickAsync();

                // Assert
                await Assertions.Expect(CreateButton(page)).ToBeVisibleAsync();

                // Act : écran Match, filtre par Compétition — avec une seule Compétition par Équipe
                // ici, choisir une Compétition désambiguïse son Équipe (voir MatchService.ResolveCreateTargetTeamId).
                await OpenTabAsync(page, "Match", "matchs");

                // Assert
                await AssertTousSelectedAndCreateHiddenAsync(page, ".competition-selector button");

                // Act : label = nom d'Équipe ici, une Compétition par Équipe sur -11/-13.
                await Chip(page, ".competition-selector button", TeamA).ClickAsync();

                // Assert
                await Assertions.Expect(CreateButton(page)).ToBeVisibleAsync();
            }
            finally
            {
                await page.Context.CloseAsync();
            }
        }
        finally
        {
            if (userId is { } id)
            {
                await fixture.DeleteUserAsync(adminPage, id);
            }

            await adminPage.Context.CloseAsync();
        }
    }

    private static ILocator Chip(IPage page, string chipSelector, string label) =>
        page.Locator(chipSelector, new PageLocatorOptions { HasTextString = label });

    private static ILocator CreateButton(IPage page) =>
        page.Locator(".list-actions button", new PageLocatorOptions { HasTextString = "Créer" });

    /// <summary>
    /// Assertion unique pour l'état par défaut : chips "Tous" + une par Équipe, "Tous" actif, et
    /// bouton "+ Créer" caché faute de cible non ambiguë.
    /// </summary>
    private static async Task AssertTousSelectedAndCreateHiddenAsync(IPage page, string chipSelector)
    {
        await Assertions.Expect(page.Locator(chipSelector)).ToHaveCountAsync(3);
        await Assertions.Expect(Chip(page, chipSelector, "Tous")).ToHaveClassAsync("active");
        await Assertions.Expect(CreateButton(page)).Not.ToBeVisibleAsync();
    }
}

using Microsoft.Playwright;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// Préférences (⚙, spec §7.1, issue #28) : horizon d'affichage des Matchs, seul réglage en v1,
/// accessible à tout rôle. Contre le vrai projet Supabase — pas de mock (voir TrainingScreenFixture).
/// </summary>
[Collection(BackendFixtureCollection.Name)]
public sealed class PreferencesMenuTests(TrainingScreenFixture fixture)
{
    private const string PlayerEmail = "joueur@yopmail.com";

    [Fact]
    public async Task DefaultHorizon_IsOneMonth()
    {
        // Arrange
        var page = await fixture.LoginAsync(PlayerEmail);
        try
        {
            // Act
            await page.Locator("button.gear-button").ClickAsync();

            // Assert
            await Assertions.Expect(HorizonButton(page, "1 mois")).ToHaveClassAsync("active");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task SelectingHorizon_ClosesMenu()
    {
        // Arrange
        var page = await fixture.LoginAsync(PlayerEmail);
        try
        {
            await page.Locator("button.gear-button").ClickAsync();

            // Act
            await HorizonButton(page, "3 mois").ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator(".settings-menu")).Not.ToBeVisibleAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task SelectingHorizon_MarksItActive()
    {
        // Arrange : le menu se ferme tout seul après un choix (SelectingHorizon_ClosesMenu),
        // donc rouvert ici pour vérifier l'état plutôt que de rester sur l'écran juste après le clic.
        var page = await fixture.LoginAsync(PlayerEmail);
        try
        {
            await page.Locator("button.gear-button").ClickAsync();
            await HorizonButton(page, "3 mois").ClickAsync();

            // Act
            await page.Locator("button.gear-button").ClickAsync();

            // Assert
            await Assertions.Expect(HorizonButton(page, "3 mois")).ToHaveClassAsync("active");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task HorizonSelection_PersistsAfterReload()
    {
        // Arrange : le choix n'est retenu qu'en localStorage (pas de table dédiée).
        var page = await fixture.LoginAsync(PlayerEmail);
        try
        {
            await page.Locator("button.gear-button").ClickAsync();
            await HorizonButton(page, "3 mois").ClickAsync();

            // Act
            await page.ReloadAsync();
            await page.WaitForSelectorAsync(".card-list, .empty");
            await page.Locator("button.gear-button").ClickAsync();

            // Assert
            await Assertions.Expect(HorizonButton(page, "3 mois")).ToHaveClassAsync("active");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    private static ILocator HorizonButton(IPage page, string label) =>
        page.Locator($".settings-menu button:has-text('{label}')");
}

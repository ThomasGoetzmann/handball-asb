using Microsoft.Playwright;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// Préférence de page d'accueil par défaut (issue #77, résolution #70) : section "Page d'accueil
/// par défaut" du panneau Préférences, et redirection de `/` (Pages/Home.razor) qui en découle.
/// Contre le Supabase local — pas de mock (voir TrainingScreenFixture), compte `entraineur.local@yopmail.com`.
/// </summary>
[Collection(BackendFixtureCollection.Name)]
public sealed class HomePreferenceTests(TrainingScreenFixture fixture)
{
    private const string CoachEmail = "entraineur.local@yopmail.com";

    [Fact]
    public async Task DefaultHomeView_IsTrainings()
    {
        // Arrange
        var page = await fixture.LoginAsync(CoachEmail);
        try
        {
            // Act
            await OpenPreferencesPanelAsync(page);

            // Assert
            await Assertions.Expect(HomeViewButton(page, "Entraînement")).ToHaveClassAsync("active");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task SelectingMatches_MarksItActiveAndPersistsAfterReload()
    {
        // Arrange
        var page = await fixture.LoginAsync(CoachEmail);
        try
        {
            await OpenPreferencesPanelAsync(page);

            // Act
            await HomeViewButton(page, "Match").ClickAsync();

            // Assert
            await Assertions.Expect(HomeViewButton(page, "Match")).ToHaveClassAsync("active");

            // Act : persistance en localStorage, vérifiée après un rechargement à froid.
            // Préférences est une page (/preferences) : le rechargement y reste, pas de liste à attendre.
            await page.ReloadAsync();
            await Assertions.Expect(page.Locator(".preferences-panel")).ToBeVisibleAsync();

            // Assert
            await Assertions.Expect(HomeViewButton(page, "Match")).ToHaveClassAsync("active");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task WithMatchesPreference_HomeRedirectsToMatches()
    {
        // Arrange
        var page = await fixture.LoginAsync(CoachEmail);
        try
        {
            await OpenPreferencesPanelAsync(page);
            await HomeViewButton(page, "Match").ClickAsync();

            // Act
            await page.GotoAsync(TrainingScreenFixture.BaseUrl);

            // Assert
            await page.WaitForURLAsync("**/matchs");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    private static async Task OpenPreferencesPanelAsync(IPage page)
    {
        await page.Locator("button.gear-button").ClickAsync();
        await page.Locator(".settings-menu button:has-text('Préférences')").ClickAsync();
        await page.WaitForURLAsync("**/preferences");
        await Assertions.Expect(page.Locator(".preferences-panel")).ToBeVisibleAsync();
    }

    private static ILocator HomeViewButton(IPage page, string label) =>
        page.Locator($".preferences-options button:has-text('{label}')");
}

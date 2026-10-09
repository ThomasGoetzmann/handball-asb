using Microsoft.Playwright;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// En-tête clickable : ramener à l'accueil (issue #67).
/// La marque ASB (logo + "ASB Handball") doit être clickable et naviguer vers la page d'accueil.
/// </summary>
[Collection(BackendFixtureCollection.Name)]
public sealed class HeaderNavigationTests(TrainingScreenFixture fixture)
{
    private const string PlayerEmail = "joueur01.local@yopmail.com";

    [Fact]
    public async Task HeaderBrand_IsClickable_AndNavigatesToHome()
    {
        // Arrange
        var page = await fixture.LoginAsync(PlayerEmail);
        try
        {
            // Navigate to profil first to have a different URL (issue #79 : le bloc icône+nom
            // navigue directement, l'entrée "Profil" du sous-menu ⚙ a disparu)
            await page.Locator(".user-name").ClickAsync();
            await page.WaitForURLAsync("**/profil");

            // Act
            var brandLink = page.Locator(".brand-inline");
            await Assertions.Expect(brandLink).ToHaveAttributeAsync("href", "/");
            await Assertions.Expect(brandLink).ToHaveAttributeAsync("title", "Retour à l'accueil");

            // Assert - verify it's an anchor tag (by checking it responds to click)
            await brandLink.ClickAsync();

            // After clicking, we should be redirected to /entrainements (via Home.razor redirect)
            await page.WaitForURLAsync("**/entrainements");
            await Assertions.Expect(page.Locator(".app-shell")).ToBeVisibleAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task HeaderBrand_HasHoverEffect()
    {
        // Arrange
        var page = await fixture.LoginAsync(PlayerEmail);
        try
        {
            // Act - hover over the brand link
            var brandLink = page.Locator(".brand-inline");

            // Get background color without hover (initial)
            var initialBgColor = await brandLink.EvaluateAsync<string>("el => window.getComputedStyle(el).backgroundColor");

            await brandLink.HoverAsync();

            // Assert - ToHaveCSSAsync réessaie jusqu'au délai : la couleur passe par une
            // transition CSS (150 ms), une lecture immédiate après le survol verrait encore l'ancienne.
            await Assertions.Expect(brandLink).Not.ToHaveCSSAsync("background-color", initialBgColor);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}

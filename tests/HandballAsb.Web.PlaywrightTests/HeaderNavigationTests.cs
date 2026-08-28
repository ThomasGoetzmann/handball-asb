using Microsoft.Playwright;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// En-tête clickable : ramener à l'accueil (issue #67).
/// La marque ASB (logo + "ASB Handball") doit être clickable et naviguer vers la page d'accueil.
/// </summary>
[Collection(BackendFixtureCollection.Name)]
public sealed class HeaderNavigationTests(TrainingScreenFixture fixture)
{
    private const string PlayerEmail = "joueur@yopmail.com";

    [Fact]
    public async Task HeaderBrand_IsClickable_AndNavigatesToHome()
    {
        // Arrange
        var page = await fixture.LoginAsync(PlayerEmail);
        try
        {
            // Navigate to a different URL first (simulate user navigating within the app)
            // This would happen if the app had multiple routes, but since all content is on "/",
            // we'll just verify the header is clickable and is a link

            // Act
            var brandLink = page.Locator(".brand-inline");
            await Assertions.Expect(brandLink).ToHaveAttributeAsync("href", "/");
            await Assertions.Expect(brandLink).ToHaveAttributeAsync("title", "Retour à l'accueil");

            // Assert - verify it's an anchor tag (by checking it responds to click)
            await brandLink.ClickAsync();

            // After clicking, we should still be on the home page (since we started there)
            // Verify the app shell is still visible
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

            // Hover and get background color
            await brandLink.HoverAsync();
            var hoverBgColor = await brandLink.EvaluateAsync<string>("el => window.getComputedStyle(el).backgroundColor");

            // Assert - The background color should change on hover
            // A simple check that the styles are different (hover effect is applied)
            Assert.NotEqual(initialBgColor, hoverBgColor);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}

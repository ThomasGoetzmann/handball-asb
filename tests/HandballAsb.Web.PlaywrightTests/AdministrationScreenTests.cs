using Microsoft.Playwright;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// Page Administration (⚙ → Administration, spec §7.1, issue #120) : visible uniquement pour
/// l'Admin, distincte d'Équipe (Entraîneur+Admin). Contre le Supabase local — pas de mock
/// (voir TrainingScreenFixture). Ne clique jamais sur "Relancer l'import FFHB" : ce bouton
/// déclenche un vrai workflow GitHub Actions (issue #120) — pas de couverture automatisée de cet
/// effet de bord ici, seulement de la visibilité/du gating.
/// </summary>
[Collection(BackendFixtureCollection.Name)]
public sealed class AdministrationScreenTests(TrainingScreenFixture fixture)
{
    private const string CoachEmail = "entraineur.local@yopmail.com";
    private const string AdminEmail = "admin.local@yopmail.com";

    [Fact]
    public async Task SettingsGear_AdministrationItemVisibleForAdmin()
    {
        // Arrange
        var page = await fixture.LoginAsync(AdminEmail);
        try
        {
            // Act
            await page.Locator("button.gear-button").ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator(".settings-menu button:has-text('Administration')")).ToBeVisibleAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task SettingsGear_AdministrationItemHiddenForCoach()
    {
        // Arrange
        var page = await fixture.LoginAsync(CoachEmail);
        try
        {
            // Act
            await page.Locator("button.gear-button").ClickAsync();

            // Assert : réservée à l'Admin, contrairement à Équipe (Entraîneur+Admin).
            await Assertions.Expect(page.Locator(".settings-menu button:has-text('Administration')")).Not.ToBeVisibleAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task AdministrationPage_ShowsTriggerButton()
    {
        // Arrange
        var page = await fixture.LoginAsync(AdminEmail);
        try
        {
            // Act
            await page.Locator("button.gear-button").ClickAsync();
            await page.Locator(".settings-menu button:has-text('Administration')").ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator("button:has-text(\"Relancer l'import FFHB\")")).ToBeVisibleAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task AdministrationPage_ShowsAnonymizationSection()
    {
        // Arrange : Anonymisation RGPD (issue #117), déplacée de l'écran Équipe vers Administration
        // (issue #121) — réservée à l'Admin, la page elle-même n'est déjà accessible qu'à lui.
        var page = await fixture.LoginAsync(AdminEmail);
        try
        {
            // Act
            await page.Locator("button.gear-button").ClickAsync();
            await page.Locator(".settings-menu button:has-text('Administration')").ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator(".section-heading:has-text('Anonymisation')")).ToBeVisibleAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}

using Microsoft.Playwright;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// Écran Statistiques (⚙ → Statistiques, issue #121 : Taux de présence, résolution #95, sa propre
/// entrée de menu plutôt qu'une section de l'écran Équipe) — Entraîneur/Admin uniquement, jamais un
/// Joueur simple. Contre le Supabase local — comptes fixtures `entraineur.local@yopmail.com`
/// (Entraîneur) et `admin.local@yopmail.com` (Admin), issus de supabase/seed.sql (voir MembersScreenTests).
/// </summary>
[Collection(BackendFixtureCollection.Name)]
public sealed class AttendanceStatsScreenTests(TrainingScreenFixture fixture)
{
    private const string CoachEmail = "entraineur.local@yopmail.com";
    private const string AdminEmail = "admin.local@yopmail.com";

    [Fact]
    public async Task SettingsGear_StatisticsItemVisibleForCoach()
    {
        // Arrange
        var page = await fixture.LoginAsync(CoachEmail);
        try
        {
            // Act
            await page.Locator("button.gear-button").ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator(".settings-menu button:has-text('Statistiques')")).ToBeVisibleAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task SettingsGear_StatisticsItemVisibleForAdmin()
    {
        // Arrange
        var page = await fixture.LoginAsync(AdminEmail);
        try
        {
            // Act
            await page.Locator("button.gear-button").ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator(".settings-menu button:has-text('Statistiques')")).ToBeVisibleAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task StatisticsPage_ShowsAttendanceRateSection()
    {
        // Arrange
        var page = await fixture.LoginAsync(CoachEmail);
        try
        {
            // Act
            await page.Locator("button.gear-button").ClickAsync();
            await page.Locator(".settings-menu button:has-text('Statistiques')").ClickAsync();
            await page.WaitForURLAsync("**/statistiques");

            // Assert
            await Assertions.Expect(page.Locator(".section-heading:has-text('Taux de présence')")).ToBeVisibleAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}

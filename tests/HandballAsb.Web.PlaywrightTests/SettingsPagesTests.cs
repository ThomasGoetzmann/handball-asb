using Microsoft.Playwright;
using static HandballAsb.Web.PlaywrightTests.UiSteps;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// Pages du menu ⚙ qui chargent des données du backend, contre le Supabase local — comptes fixtures
/// `admin.local@yopmail.com` et `entraineur.local@yopmail.com`, issus de supabase/seed.sql.
/// - Administration (spec §7.1, issue #120) : visible uniquement pour l'Admin. Ne clique jamais sur
///   "Relancer l'import FFHB" : ce bouton déclenche un vrai workflow GitHub Actions.
/// - Statistiques (issue #121, Taux de présence) : Entraîneur/Admin, via la RPC `get_attendance_stats`.
/// Qui voit quelle entrée du menu est testé en bUnit (AppLayoutTests).
/// </summary>
[Collection(BackendFixtureCollection.Name)]
public sealed class SettingsPagesTests(TrainingScreenFixture fixture)
{
    private const string AdminEmail = "admin.local@yopmail.com";
    private const string CoachEmail = "entraineur.local@yopmail.com";

    [Fact]
    public async Task AdminOuvreAdministration_EtEntraineurOuvreStatistiques()
    {
        // Arrange
        var adminPage = await fixture.LoginAsync(AdminEmail);
        var coachPage = await fixture.LoginAsync(CoachEmail);
        try
        {
            // Act
            await OpenSettingsEntryAsync(adminPage, "Administration");

            // Assert : bouton d'import et Anonymisation RGPD (issue #117, déplacée ici par #121).
            await AssertAdministrationPageAsync(adminPage);

            // Act
            await OpenSettingsEntryAsync(coachPage, "Statistiques");
            await coachPage.WaitForURLAsync("**/statistiques");

            // Assert
            await Assertions.Expect(coachPage.Locator(".section-heading:has-text('Taux de présence')")).ToBeVisibleAsync();
        }
        finally
        {
            await adminPage.Context.CloseAsync();
            await coachPage.Context.CloseAsync();
        }
    }

    private static async Task AssertAdministrationPageAsync(IPage page)
    {
        await Assertions.Expect(page.Locator("button:has-text(\"Relancer l'import FFHB\")")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".section-heading:has-text('Anonymisation')")).ToBeVisibleAsync();
    }
}

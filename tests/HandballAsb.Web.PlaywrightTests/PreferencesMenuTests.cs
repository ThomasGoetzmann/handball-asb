using Microsoft.Playwright;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// Préférences (⚙ → Préférences, spec §7.1, issues #28/#57) : horizon d'affichage des Matchs et
/// thème, dans un panneau dédié (depuis #57 — plus de contrôles inline dans .settings-menu). Contre
/// le Supabase local — pas de mock (voir TrainingScreenFixture).
/// </summary>
[Collection(BackendFixtureCollection.Name)]
public sealed class PreferencesMenuTests(TrainingScreenFixture fixture)
{
    private const string PlayerEmail = "joueur01.local@yopmail.com";

    [Fact]
    public async Task DefaultHorizon_IsOneMonth()
    {
        // Arrange
        var page = await fixture.LoginAsync(PlayerEmail);
        try
        {
            // Act
            await OpenPreferencesPanelAsync(page);

            // Assert
            await Assertions.Expect(HorizonButton(page, "1 mois")).ToHaveClassAsync("active");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task SelectingHorizon_KeepsPanelOpenAndMarksItActive()
    {
        // Arrange : contrairement à l'ancien sous-menu ⚙, PreferencesPanel reste ouvert après un
        // choix — fermeture uniquement via son bouton ← Retour (spec #57).
        var page = await fixture.LoginAsync(PlayerEmail);
        try
        {
            await OpenPreferencesPanelAsync(page);

            // Act
            await HorizonButton(page, "3 mois").ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator(".preferences-panel")).ToBeVisibleAsync();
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
            await OpenPreferencesPanelAsync(page);
            await HorizonButton(page, "3 mois").ClickAsync();

            // Act
            // Préférences est une page (/preferences) : le rechargement y reste, pas de liste à attendre.
            await page.ReloadAsync();
            await Assertions.Expect(page.Locator(".preferences-panel")).ToBeVisibleAsync();

            // Assert
            await Assertions.Expect(HorizonButton(page, "3 mois")).ToHaveClassAsync("active");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task VersionEstAfficheeEnLectureSeule()
    {
        // Arrange : pas de build-info.json en local (généré uniquement par le workflow de
        // déploiement, cf. issue #106) — fallback "commit : dev".
        var page = await fixture.LoginAsync(PlayerEmail);
        try
        {
            // Act : la version vit sur la page À propos depuis l'issue #115.
            await page.Locator("button.gear-button").ClickAsync();
            await page.Locator(".settings-menu button:has-text('À propos')").ClickAsync();
            await page.WaitForURLAsync("**/a-propos");

            // Assert
            await Assertions.Expect(page.Locator(".version-info")).ToHaveTextAsync("commit : dev");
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

    private static ILocator HorizonButton(IPage page, string label) =>
        page.Locator($".preferences-options button:has-text('{label}')");
}

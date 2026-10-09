using Microsoft.Playwright;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// UI Profil (issues #56/#60) : renommage persisté et unicité du nom d'affichage en base.
/// L'affichage de la page est testé en bUnit (ProfilePageTests). Contre le Supabase local — comptes fixtures
/// `joueur01.local@yopmail.com`/`entraineur.local@yopmail.com`, issus de supabase/seed.sql (voir TrainingScreenFixture).
/// </summary>
[Collection(BackendFixtureCollection.Name)]
public sealed class ProfileScreenTests(TrainingScreenFixture fixture)
{
    private const string PlayerEmail = "joueur01.local@yopmail.com";
    private const string CoachEmail = "entraineur.local@yopmail.com";

    [Fact]
    public async Task RenameDisplayName_UpdatesToplineAndPersistsAfterReload()
    {
        // Arrange
        var page = await fixture.LoginAsync(PlayerEmail);
        var renamed = $"Joueur-{Guid.NewGuid():N}"[..16];
        string? original = null;
        try
        {
            await OpenProfilePanelAsync(page);
            var input = page.Locator(".profile-panel input[type=text]");
            original = await input.InputValueAsync();

            // Act
            await input.FillAsync(renamed);
            await page.Locator(".profile-panel > button:has-text('Enregistrer')").ClickAsync();

            // Assert : topline mise à jour sans recharger (spec #56 — pas d'historique de rendu à revoir).
            await Assertions.Expect(page.Locator(".user-name")).ToContainTextAsync(renamed);

            // Act : persiste après reload.
            await page.ReloadAsync();
            await page.WaitForSelectorAsync(".profile-panel");
            var displayNameInputAfterReload = page.Locator(".profile-panel input[type=text]");
            await Assertions.Expect(displayNameInputAfterReload).Not.ToHaveValueAsync(string.Empty);

            // Assert
            await Assertions.Expect(page.Locator(".profile-panel input[type=text]")).ToHaveValueAsync(renamed);
        }
        finally
        {
            // Restaure le nom d'origine : compte fixture partagé par tous les autres tests Playwright.
            if (original is not null)
            {
                // Navigue vers le profil si pas déjà sur la page
                if (!page.Url.EndsWith("/profil"))
                {
                    await page.Locator(".user-name").ClickAsync();
                    await page.WaitForURLAsync("**/profil");
                }

                await page.Locator(".profile-panel input[type=text]").FillAsync(original);
                await page.Locator(".profile-panel > button:has-text('Enregistrer')").ClickAsync();
            }

            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task RenameDisplayName_ToNameAlreadyTaken_ShowsError()
    {
        // Arrange : le nom déjà pris par l'Entraîneur — contrainte unique globale (spec #56),
        // pas de repli sur une unicité par Équipe.
        var coachPage = await fixture.LoginAsync(CoachEmail);
        var playerPage = await fixture.LoginAsync(PlayerEmail);
        try
        {
            await OpenProfilePanelAsync(coachPage);
            var coachDisplayName = await coachPage.Locator(".profile-panel input[type=text]").InputValueAsync();

            await OpenProfilePanelAsync(playerPage);

            // Act
            await playerPage.Locator(".profile-panel input[type=text]").FillAsync(coachDisplayName);
            await playerPage.Locator(".profile-panel > button:has-text('Enregistrer')").ClickAsync();

            // Assert
            await Assertions.Expect(playerPage.Locator(".profile-panel .error")).ToContainTextAsync("déjà pris");
        }
        finally
        {
            await coachPage.Context.CloseAsync();
            await playerPage.Context.CloseAsync();
        }
    }

    private static async Task OpenProfilePanelAsync(IPage page)
    {
        // Le bloc icône+nom de l'en-tête navigue directement (issue #79) — plus d'entrée "Profil"
        // dans le sous-menu ⚙.
        await page.Locator(".user-name").ClickAsync();
        await page.WaitForURLAsync("**/profil");

        // Le panneau s'affiche avant la fin du chargement (nom d'affichage/Adhésions, tous deux
        // async, OnInitializedAsync) : attendre que le champ soit rempli avant d'interagir avec
        // lui, sinon une lecture immédiate de sa valeur (InputValueAsync) peut tomber sur "".
        var displayNameInput = page.Locator(".profile-panel input[type=text]");
        await Assertions.Expect(displayNameInput).Not.ToHaveValueAsync(string.Empty);
    }
}

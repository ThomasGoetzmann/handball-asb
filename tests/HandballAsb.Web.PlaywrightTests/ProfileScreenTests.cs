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
    public async Task JoueurRenomme_PersisteApresRechargement_MaisPasVersUnNomDejaPris()
    {
        // Arrange
        var coachPage = await fixture.LoginAsync(CoachEmail);
        var page = await fixture.LoginAsync(PlayerEmail);
        var input = page.Locator(".profile-panel input[type=text]");
        var renamed = $"Joueur-{Guid.NewGuid():N}"[..16];
        string? original = null;
        try
        {
            await OpenProfilePanelAsync(coachPage);
            var coachDisplayName = await coachPage.Locator(".profile-panel input[type=text]").InputValueAsync();

            await OpenProfilePanelAsync(page);
            original = await input.InputValueAsync();

            // Act
            await SaveDisplayNameAsync(page, renamed);

            // Act : rechargement une fois la sauvegarde terminée.
            // Le nom dans l'en-tête sert ici d'attente, son affichage est testé en bUnit.
            await Assertions.Expect(page.Locator(".user-name")).ToContainTextAsync(renamed);
            await page.ReloadAsync();
            await page.WaitForSelectorAsync(".profile-panel");

            // Assert
            await Assertions.Expect(input).ToHaveValueAsync(renamed);

            // Act : le nom déjà pris par l'Entraîneur — contrainte unique globale (spec #56),
            // pas de repli sur une unicité par Équipe.
            await SaveDisplayNameAsync(page, coachDisplayName);

            // Assert
            await Assertions.Expect(page.Locator(".profile-panel .error")).ToContainTextAsync("déjà pris");
        }
        finally
        {
            // Restaure le nom d'origine : compte fixture partagé par tous les autres tests Playwright.
            if (original is not null)
            {
                await SaveDisplayNameAsync(page, original);
                await Assertions.Expect(page.Locator(".user-name")).ToContainTextAsync(original);
            }

            await coachPage.Context.CloseAsync();
            await page.Context.CloseAsync();
        }
    }

    private static async Task SaveDisplayNameAsync(IPage page, string displayName)
    {
        await page.Locator(".profile-panel input[type=text]").FillAsync(displayName);
        await page.Locator(".profile-panel > button:has-text('Enregistrer')").ClickAsync();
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
        await Assertions.Expect(page.Locator(".profile-panel input[type=text]")).Not.ToHaveValueAsync(string.Empty);
    }
}

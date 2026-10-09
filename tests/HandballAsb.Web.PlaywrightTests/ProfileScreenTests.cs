using Microsoft.Playwright;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// UI Profil (bloc icône+nom de l'en-tête → Profil, issues #56/#60/#79) : nom d'affichage self-service, email en lecture seule et
/// tableau des Adhésions actives. Contre le Supabase local — comptes fixtures
/// `joueur01.local@yopmail.com`/`entraineur.local@yopmail.com`, issus de supabase/seed.sql (voir TrainingScreenFixture).
/// </summary>
[Collection(BackendFixtureCollection.Name)]
public sealed class ProfileScreenTests(TrainingScreenFixture fixture)
{
    private const string PlayerEmail = "joueur01.local@yopmail.com";
    private const string CoachEmail = "entraineur.local@yopmail.com";

    [Fact]
    public async Task UserNameLink_NavigatesToProfile_ForEveryRole()
    {
        // Arrange / Act — le bloc icône+nom (issue #79) remplace l'ancienne entrée "Profil" du
        // sous-menu ⚙ : jamais réservé Entraîneur/Admin, contrairement à Annuler des
        // Entraînements/Équipe.
        var playerPage = await fixture.LoginAsync(PlayerEmail);
        var coachPage = await fixture.LoginAsync(CoachEmail);
        try
        {
            // Assert
            await Assertions.Expect(playerPage.Locator(".user-name")).ToHaveAttributeAsync("href", "/profil");
            await Assertions.Expect(coachPage.Locator(".user-name")).ToHaveAttributeAsync("href", "/profil");
        }
        finally
        {
            await playerPage.Context.CloseAsync();
            await coachPage.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task ProfilePanel_ShowsEmailReadOnly()
    {
        // Arrange
        var page = await fixture.LoginAsync(PlayerEmail);
        try
        {
            // Act
            await OpenProfilePanelAsync(page);

            // Assert
            await Assertions.Expect(page.Locator(".profile-readonly span")).ToHaveTextAsync(PlayerEmail);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task ProfilePanel_MembershipsTable_MarksHeldRoleOnlyForPlayer()
    {
        // Arrange : compte fixture Joueur pur — colonne Joueur cochée, Entraîneur non cochée.
        var page = await fixture.LoginAsync(PlayerEmail);
        try
        {
            // Act
            await OpenProfilePanelAsync(page);
            var row = page.Locator(".memberships-table tbody tr").First;

            // Assert
            await Assertions.Expect(row.Locator("td").Nth(1).Locator("i.bi-check-lg")).ToBeVisibleAsync();
            await Assertions.Expect(row.Locator("td").Nth(2).Locator("i.bi-x-lg")).ToBeVisibleAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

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
    public async Task RenameDisplayName_ToBlank_ShowsValidationError()
    {
        // Arrange : pas de <form>/bouton submit — le required HTML n'intercepte rien,
        // la validation vient du service (spec #56 : non vide après trim).
        var page = await fixture.LoginAsync(PlayerEmail);
        try
        {
            await OpenProfilePanelAsync(page);

            // Act
            await page.Locator(".profile-panel input[type=text]").FillAsync("   ");
            await page.Locator(".profile-panel > button:has-text('Enregistrer')").ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator(".profile-panel .error")).ToContainTextAsync("vide");
        }
        finally
        {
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

using Microsoft.Playwright;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// Bénévole pur (Rôle global `club`, sans aucune Adhésion — issue #191) : la redirection par
/// défaut de "/" (Pages/Home.razor) doit l'envoyer vers Calendrier plutôt que vers
/// Entraînement/Match, qui le bloqueraient sur "Aucune Équipe trouvée" (AppLayout). Compte
/// jetable créé via le parcours Inscrire (`AdminEmail`, écran Membres), comme
/// `MembersListScreenTests.CreateMemberViaInscrireAsync`.
/// </summary>
[Collection(BackendFixtureCollection.Name)]
public sealed class CalendrierAccessWithoutTeamTests(TrainingScreenFixture fixture)
{
    private const string AdminEmail = "admin.local@yopmail.com";

    [Fact]
    public async Task WithoutAnyTeam_LoginRedirectsToCalendrier()
    {
        // Arrange
        var adminPage = await fixture.LoginAsync(AdminEmail);
        var displayName = $"Recrue Bénévole {Guid.NewGuid():N}";
        var email = $"benevole-{Guid.NewGuid():N}@example.com";
        Guid? userId = null;
        try
        {
            userId = await CreateVolunteerViaInscrireAsync(adminPage, email, displayName);

            // Act
            var page = await fixture.LoginAsync(email);
            try
            {
                // Assert
                await page.WaitForURLAsync("**/calendrier");
            }
            finally
            {
                await page.Context.CloseAsync();
            }
        }
        finally
        {
            if (userId is { } id)
            {
                await fixture.DeleteUserAsync(adminPage, id);
            }

            await adminPage.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task WithoutAnyTeam_TabBarHidesTrainingAndMatch()
    {
        // Arrange
        var adminPage = await fixture.LoginAsync(AdminEmail);
        var displayName = $"Recrue Bénévole {Guid.NewGuid():N}";
        var email = $"benevole-{Guid.NewGuid():N}@example.com";
        Guid? userId = null;
        try
        {
            userId = await CreateVolunteerViaInscrireAsync(adminPage, email, displayName);

            // Act
            var page = await fixture.LoginAsync(email);
            try
            {
                // Assert
                await AssertTrainingAndMatchTabsHiddenAsync(page);
            }
            finally
            {
                await page.Context.CloseAsync();
            }
        }
        finally
        {
            if (userId is { } id)
            {
                await fixture.DeleteUserAsync(adminPage, id);
            }

            await adminPage.Context.CloseAsync();
        }
    }

    private static async Task AssertTrainingAndMatchTabsHiddenAsync(IPage page)
    {
        await Assertions.Expect(page.Locator(".tab-bar a:has-text('Entraînement')")).Not.ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".tab-bar a:has-text('Match')")).Not.ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".tab-bar a:has-text('Calendrier')")).ToBeVisibleAsync();
    }

    /// <summary>
    /// Crée un Utilisateur via le parcours Inscrire (issue #181) avec le seul Rôle global
    /// Bénévole (pas d'Équipe à cocher). Retourne son id, résolu via
    /// <see cref="TrainingScreenFixture.ResolveUserIdByEmailAsync"/> (l'écran Membres n'expose
    /// pas <c>data-user-id</c> par ligne).
    /// </summary>
    private async Task<Guid> CreateVolunteerViaInscrireAsync(IPage page, string email, string displayName)
    {
        await page.GotoAsync($"{TrainingScreenFixture.BaseUrl}/membres");
        await page.WaitForSelectorAsync(".members-list-search-bar");

        await page.Locator(".members-inscrire-button").ClickAsync();
        await page.Locator(".member-wizard-form input[type=email]").FillAsync(email);
        await page.Locator(".member-wizard-form input[type=text]").FillAsync(displayName);
        await page.Locator(".member-role-chips button:has-text('Bénévole')").ClickAsync();
        await page.Locator(".member-wizard-form button:has-text(\"Créer l'Inscription\")").ClickAsync();
        await page.Locator(".member-wizard-btn-primary").ClickAsync();

        var row = page.Locator($"tr:has-text('{displayName}')");
        await Assertions.Expect(row).ToBeVisibleAsync();
        return await fixture.ResolveUserIdByEmailAsync(page, email);
    }
}

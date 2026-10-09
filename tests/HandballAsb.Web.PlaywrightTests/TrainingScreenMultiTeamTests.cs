using Microsoft.Playwright;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// Sélecteur d'Équipe de l'écran Entraînement pour un Utilisateur multi-Adhésions (issue #159) —
/// compte fixture `admin.local@yopmail.com` (Admin, gerer_adhesions global) pour créer un Entraîneur
/// jetable sur deux Équipes (-11 et -13, seedées par #156), jamais réutilisées par les autres
/// tests fixtures mono-Équipe (`entraineur.local@yopmail.com` reste sur SM) — supprimé en fin de test
/// (`delete-user`, cascade sur les Adhésions).
/// </summary>
[Collection(BackendFixtureCollection.Name)]
public sealed class TrainingScreenMultiTeamTests(TrainingScreenFixture fixture)
{
    private const string AdminEmail = "admin.local@yopmail.com";
    private const string TeamA = "-11";
    private const string TeamB = "-13";

    [Fact]
    public async Task CoachOnTwoTeams_SeesChipsAndTousByDefault_CreateButtonNeedsExplicitTeam()
    {
        // Arrange : Entraîneur jetable sur -11 ET -13 (Admin, gerer_adhesions global).
        var adminPage = await fixture.LoginAsync(AdminEmail);
        var displayName = $"Recrue Multi {Guid.NewGuid():N}";
        var email = $"multi-{Guid.NewGuid():N}@example.com";
        Guid? userId = null;
        try
        {
            userId = await CreateCoachOnTeamsAsync(adminPage, email, displayName, TeamA, TeamB);

            // Act
            var page = await fixture.LoginAsync(email);
            try
            {
                await page.Locator(".tab-bar a:has-text('Entraînement')").ClickAsync();
                await page.WaitForURLAsync("**/entrainements");
                await page.WaitForSelectorAsync(".card-list, .empty");

                // Assert : chips "Tous" + une par Équipe (issue #159, jamais de repli sur une seule
                // Équipe implicite dès qu'il y en a plusieurs).
                var chips = page.Locator(".team-selector button");
                await Assertions.Expect(chips).ToHaveCountAsync(3);
                await Assertions.Expect(page.Locator(".team-selector button", new PageLocatorOptions { HasTextString = "Tous" })).ToHaveClassAsync("active");

                // Assert : "Tous" sélectionné par défaut, deux Équipes coachables → bouton "+ Créer"
                // caché (aucun choix implicite possible, voir TrainingService.ResolveCreateTargetTeamId).
                await Assertions.Expect(page.Locator(".list-actions button", new PageLocatorOptions { HasTextString = "Créer" })).Not.ToBeVisibleAsync();

                // Act : choix explicite d'une Équipe précise.
                await page.Locator(".team-selector button", new PageLocatorOptions { HasTextString = TeamA }).ClickAsync();

                // Assert : le bouton "+ Créer" réapparaît, ciblant cette Équipe précise.
                await Assertions.Expect(page.Locator(".list-actions button", new PageLocatorOptions { HasTextString = "Créer" })).ToBeVisibleAsync();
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

    /// <summary>
    /// Crée un Utilisateur via le parcours Inscrire (écran Membres, issue #181) avec le Rôle
    /// Entraîneur et une Adhésion sur chacune des Équipes données en un seul appel atomique
    /// (remplace l'ancien détour par la matrice de l'écran Équipe, retiré — issue #182). Retourne
    /// son id, résolu via <see cref="TrainingScreenFixture.ResolveUserIdByEmailAsync"/> (l'écran
    /// Membres n'expose pas <c>data-user-id</c> par ligne).
    /// </summary>
    private async Task<Guid> CreateCoachOnTeamsAsync(IPage page, string email, string displayName, params string[] teamNames)
    {
        await page.GotoAsync($"{TrainingScreenFixture.BaseUrl}/membres");
        await page.WaitForSelectorAsync(".members-list-search-bar");

        await page.Locator(".members-inscrire-button").ClickAsync();
        await page.Locator(".member-wizard-form input[type=email]").FillAsync(email);
        await page.Locator(".member-wizard-form input[type=text]").FillAsync(displayName);
        await page.Locator(".member-role-chips button:has-text('Entraîneur')").ClickAsync();
        foreach (var teamName in teamNames)
        {
            await page.Locator(".member-role-accordion .member-role-chips button", new PageLocatorOptions { HasTextString = teamName }).ClickAsync();
        }
        await page.Locator(".member-wizard-form button:has-text(\"Créer l'Inscription\")").ClickAsync();
        await page.Locator(".member-wizard-btn-primary").ClickAsync();

        var row = page.Locator($"tr:has-text('{displayName}')");
        await Assertions.Expect(row).ToBeVisibleAsync();
        return await fixture.ResolveUserIdByEmailAsync(page, email);
    }
}

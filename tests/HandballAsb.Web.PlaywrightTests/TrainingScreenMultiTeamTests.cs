using Microsoft.Playwright;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// Sélecteur d'Équipe de l'écran Entraînement pour un Utilisateur multi-Adhésions (issue #159) —
/// compte fixture `admin@yopmail.com` (Admin, gerer_adhesions global) pour créer un Entraîneur
/// jetable sur deux Équipes (-11 et -13, seedées par #156), jamais réutilisées par les autres
/// tests fixtures mono-Équipe (`entraineur@yopmail.com` reste sur SM) — supprimé en fin de test
/// (`delete-user`, cascade sur les Adhésions).
/// </summary>
[Collection(BackendFixtureCollection.Name)]
public sealed class TrainingScreenMultiTeamTests(TrainingScreenFixture fixture)
{
    private const string AdminEmail = "admin@yopmail.com";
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
            var id = await CreateMemberAsync(adminPage, email, displayName);
            userId = id;
            var row = adminPage.Locator($".member-row[data-user-id='{id}']");
            await ToggleCoachCheckboxAsync(adminPage, row, TeamA);
            await ToggleCoachCheckboxAsync(adminPage, row, TeamB);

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

    private static async Task OpenMembersPanelAsync(IPage page)
    {
        await page.Locator("button.gear-button").ClickAsync();
        await page.Locator(".settings-menu button:has-text('Équipe')").ClickAsync();
        await page.WaitForURLAsync("**/equipes");
        await page.WaitForSelectorAsync(".members-table");
    }

    /// <summary>
    /// Crée un Utilisateur via le parcours Inscrire (écran Membres, issue #181 — la création a été
    /// retirée de l'écran Équipe) avec le seul Rôle global Bénévole, puis rouvre le panneau Équipe
    /// pour y cocher les Adhésions Entraîneur multi-Équipes de ce test.
    /// </summary>
    private static async Task<Guid> CreateMemberAsync(IPage page, string email, string displayName)
    {
        await page.GotoAsync($"{TrainingScreenFixture.BaseUrl}/membres");
        await page.WaitForSelectorAsync(".members-list-search-bar");

        await page.Locator(".members-inscrire-button").ClickAsync();
        await page.Locator(".member-wizard-form input[type=email]").FillAsync(email);
        await page.Locator(".member-wizard-form input[type=text]").FillAsync(displayName);
        await page.Locator(".member-role-chips button:has-text('Bénévole')").ClickAsync();
        await page.Locator(".member-wizard-form button:has-text(\"Créer l'Inscription\")").ClickAsync();
        await page.Locator(".member-wizard-btn-primary").ClickAsync();

        await OpenMembersPanelAsync(page);
        var row = page.Locator($".member-row:has-text('{displayName}')");
        await Assertions.Expect(row).ToBeVisibleAsync();
        var userId = await row.GetAttributeAsync("data-user-id");
        return Guid.Parse(userId!);
    }

    /// <summary>
    /// Coche la case Entraîneur de la colonne d'une Équipe donnée, identifiée par son nom d'en-tête
    /// (colonnes dans l'ordre de <c>MembersService.LoadTeamsAsync</c>, deux cases par Équipe —
    /// Joueur puis Entraîneur, voir Members.razor).
    /// </summary>
    private static async Task ToggleCoachCheckboxAsync(IPage page, ILocator row, string teamName)
    {
        var teamHeaders = await page.Locator(".members-table thead tr:first-child th[colspan='2']").AllTextContentsAsync();
        var teamIndex = teamHeaders.ToList().IndexOf(teamName);
        Assert.True(teamIndex >= 0, $"Colonne Équipe '{teamName}' introuvable dans l'en-tête Gestion d'équipes.");

        var coachCheckbox = row.Locator("input[type=checkbox]").Nth(teamIndex * 2 + 1);
        await coachCheckbox.CheckAsync();
        await Assertions.Expect(coachCheckbox).ToBeCheckedAsync();
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
    }
}

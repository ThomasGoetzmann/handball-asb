using Microsoft.Playwright;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// Sélecteur de Compétition de l'écran Match pour un Utilisateur multi-Adhésions (issue #160) —
/// même montage jetable que <see cref="TrainingScreenMultiTeamTests"/> (compte `admin@yopmail.com`,
/// Entraîneur créé sur -11 et -13, chacune une seule Compétition, migration `seed_teams_competitions`)
/// : contrairement à l'Entraînement, le filtre Match porte sur la Compétition, pas sur l'Équipe —
/// avec une seule Compétition par Équipe ici, le nombre de chips reste identique (Tous + 2), mais la
/// résolution de la cible du bouton "+ Créer" diffère (voir <see cref="HandballAsb.Web.Matches.MatchService.ResolveCreateTargetTeamId"/>) :
/// choisir une Compétition désambiguïse toujours son Équipe, même avec plusieurs Équipes coachables.
/// </summary>
[Collection(BackendFixtureCollection.Name)]
public sealed class MatchScreenMultiTeamTests(TrainingScreenFixture fixture)
{
    private const string AdminEmail = "admin@yopmail.com";
    private const string TeamA = "-11";
    private const string TeamB = "-13";

    [Fact]
    public async Task CoachOnTwoTeams_SeesChipsAndTousByDefault_CreateButtonNeedsExplicitCompetition()
    {
        // Arrange : Entraîneur jetable sur -11 ET -13 (Admin, gerer_adhesions global).
        var adminPage = await fixture.LoginAsync(AdminEmail);
        var displayName = $"Recrue Multi Match {Guid.NewGuid():N}";
        var email = $"multi-match-{Guid.NewGuid():N}@example.com";
        Guid? userId = null;
        try
        {
            userId = await CreateCoachOnTeamsAsync(adminPage, email, displayName, TeamA, TeamB);

            // Act
            var page = await fixture.LoginAsync(email);
            try
            {
                await page.Locator(".tab-bar a:has-text('Match')").ClickAsync();
                await page.WaitForURLAsync("**/matchs");
                await page.WaitForSelectorAsync(".card-list, .empty");

                // Assert : chips "Tous" + une par Compétition, à travers les 2 Équipes (issue #160,
                // même principe que #159 côté Entraînement).
                var chips = page.Locator(".competition-selector button");
                await Assertions.Expect(chips).ToHaveCountAsync(3);
                await Assertions.Expect(page.Locator(".competition-selector button", new PageLocatorOptions { HasTextString = "Tous" })).ToHaveClassAsync("active");

                // Assert : "Tous" sélectionné par défaut, deux Équipes coachables → bouton "+ Créer"
                // caché (même ambiguïté que l'Entraînement quand aucune Compétition précise n'est choisie).
                await Assertions.Expect(page.Locator(".list-actions button", new PageLocatorOptions { HasTextString = "Créer" })).Not.ToBeVisibleAsync();

                // Act : choix explicite d'une Compétition précise (label = nom d'Équipe ici, une
                // Compétition par Équipe sur -11/-13, migration seed_teams_competitions).
                await page.Locator(".competition-selector button", new PageLocatorOptions { HasTextString = TeamA }).ClickAsync();

                // Assert : le bouton "+ Créer" réapparaît, la Compétition choisie désambiguïsant son
                // Équipe (contrairement au cas "Tous" ci-dessus).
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

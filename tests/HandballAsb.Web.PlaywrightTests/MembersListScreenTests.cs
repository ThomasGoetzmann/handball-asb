using Microsoft.Playwright;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// UI écran Membres (issue #180, liste en lecture seule + recherche), contre le vrai projet Supabase
/// — comptes fixtures `admin@yopmail.com` (Admin) et `entraineur@yopmail.com` (Entraîneur), déjà en
/// base. Coexiste avec l'écran Équipe (`/equipes`, voir MembersScreenTests.cs) : réutilise son
/// formulaire de création pour peupler un Utilisateur de test, puis le supprime via `delete-user`
/// (finally) — jamais de suppression physique dans l'app réelle (CONTEXT.md), mais un fixture de
/// test n'a pas vocation à persister.
/// </summary>
[Collection(BackendFixtureCollection.Name)]
public sealed class MembersListScreenTests(TrainingScreenFixture fixture)
{
    private const string CoachEmail = "entraineur@yopmail.com";
    private const string AdminEmail = "admin@yopmail.com";

    [Fact]
    public async Task DirectUrlAccess_ByCoach_RedirectsAway()
    {
        // Arrange : l'Entraîneur a perdu gerer_utilisateurs (issue #179) — jamais d'accès à l'écran Membres.
        var page = await fixture.LoginAsync(CoachEmail);
        try
        {
            // Act
            await page.GotoAsync($"{TrainingScreenFixture.BaseUrl}/membres");

            // Assert
            await page.WaitForSelectorAsync(".app-shell");
            Assert.DoesNotContain("/membres", page.Url);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task SettingsGear_MembersItemVisibleForAdminHiddenForCoach()
    {
        // Arrange
        var adminPage = await fixture.LoginAsync(AdminEmail);
        var coachPage = await fixture.LoginAsync(CoachEmail);
        try
        {
            // Act
            await adminPage.Locator("button.gear-button").ClickAsync();
            await coachPage.Locator("button.gear-button").ClickAsync();

            // Assert
            await Assertions.Expect(adminPage.Locator(".settings-menu button:has-text('Membres')")).ToBeVisibleAsync();
            await Assertions.Expect(coachPage.Locator(".settings-menu button:has-text('Membres')")).Not.ToBeVisibleAsync();
        }
        finally
        {
            await adminPage.Context.CloseAsync();
            await coachPage.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task DirectUrlAccess_ByAdmin_ShowsMembersTable()
    {
        // Arrange
        var page = await fixture.LoginAsync(AdminEmail);
        try
        {
            // Act
            await OpenMembersListAsync(page);

            // Assert
            await Assertions.Expect(page.Locator(".members-table")).ToBeVisibleAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task SearchInput_FiltersByNameCaseAndAccentInsensitive()
    {
        // Arrange
        var page = await fixture.LoginAsync(AdminEmail);
        var displayName = $"Élodie {Guid.NewGuid():N}";
        var userId = await CreateMemberViaEquipesAsync(page, $"membre-{Guid.NewGuid():N}@example.com", displayName);
        try
        {
            await OpenMembersListAsync(page);

            // Act : recherche en minuscules et sans accent — doit tout de même retrouver "Élodie".
            var needleWithoutAccent = displayName.Replace("É", "e").ToLowerInvariant();
            await page.Locator(".members-list-search-bar input").FillAsync(needleWithoutAccent);

            // Assert
            await Assertions.Expect(page.Locator($"tr:has-text('{displayName}')")).ToBeVisibleAsync();
        }
        finally
        {
            await fixture.DeleteUserAsync(page, userId);
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task TeamFilter_SelectingATeam_NarrowsToJoueurEntraineurColumns()
    {
        // Arrange
        var page = await fixture.LoginAsync(AdminEmail);
        try
        {
            await OpenMembersListAsync(page);
            var select = page.Locator(".members-list-team-filter select");

            // Act : la première Équipe réelle de la liste ("" = Toutes les Équipes, "unassigned" = Bénévoles).
            var teamValue = await select.Locator("option").Nth(2).GetAttributeAsync("value");
            await select.SelectOptionAsync(teamValue!);

            // Assert : plus de colonne "Équipes" résumée, mais les 2 colonnes Joueur/Entraîneur (variante D, issue #176).
            await Assertions.Expect(page.Locator(".members-table th:has-text('Joueur')")).ToBeVisibleAsync();
            await Assertions.Expect(page.Locator(".members-table th:has-text('Entraîneur')")).ToBeVisibleAsync();
            await Assertions.Expect(page.Locator(".members-table th:has-text('Équipes')")).Not.ToBeVisibleAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task TeamFilter_Unassigned_ShowsOnlyRolesColumn()
    {
        // Arrange
        var page = await fixture.LoginAsync(AdminEmail);
        try
        {
            await OpenMembersListAsync(page);

            // Act : entrée dédiée aux Membres sans aucune Équipe (issue #180/#176).
            await page.Locator(".members-list-team-filter select").SelectOptionAsync("unassigned");

            // Assert : ni colonne "Équipes", ni colonnes Joueur/Entraîneur — toujours vide pour eux par définition.
            await Assertions.Expect(page.Locator(".members-table th:has-text('Équipes')")).Not.ToBeVisibleAsync();
            await Assertions.Expect(page.Locator(".members-table th:has-text('Joueur')")).Not.ToBeVisibleAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    /// <summary>Ouvre `/membres` directement, laisse la page sur la recherche/le tableau chargés.</summary>
    private static async Task OpenMembersListAsync(IPage page)
    {
        await page.GotoAsync($"{TrainingScreenFixture.BaseUrl}/membres");
        await page.WaitForSelectorAsync(".members-list-search-bar");
    }

    /// <summary>
    /// Crée un Utilisateur via le formulaire de l'écran Équipe existant (`/equipes`, spec #75) —
    /// l'écran Membres est encore en lecture seule à ce stade (issue #180), pas de création ici.
    /// </summary>
    private static async Task<Guid> CreateMemberViaEquipesAsync(IPage page, string email, string displayName)
    {
        await page.GotoAsync($"{TrainingScreenFixture.BaseUrl}/equipes");
        await page.WaitForSelectorAsync(".members-table");

        await page.Locator(".members-create-form input[type=email]").FillAsync(email);
        await page.Locator(".members-create-form input[type=text]").FillAsync(displayName);
        await page.Locator(".members-create-form > button").ClickAsync();

        var row = page.Locator($".member-row:has-text('{displayName}')");
        await Assertions.Expect(row).ToBeVisibleAsync();
        var userId = await row.GetAttributeAsync("data-user-id");
        return Guid.Parse(userId!);
    }
}

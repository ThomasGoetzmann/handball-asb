using Microsoft.Playwright;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// UI écran Membres (issue #180, liste en lecture seule + recherche ; issue #181, parcours Inscrire
/// et fiche Membre), contre le Supabase local — comptes fixtures `admin.local@yopmail.com` (Admin)
/// et `entraineur.local@yopmail.com` (Entraîneur), issus de supabase/seed.sql. Remplace l'écran Équipe (`/equipes`,
/// retiré — issue #182). Chaque test qui crée un Utilisateur via Inscrire le supprime ensuite via
/// `delete-user` (finally) — jamais de suppression physique dans l'app réelle (CONTEXT.md), mais un
/// fixture de test n'a pas vocation à persister.
/// </summary>
[Collection(BackendFixtureCollection.Name)]
public sealed class MembersListScreenTests(TrainingScreenFixture fixture)
{
    private const string CoachEmail = "entraineur.local@yopmail.com";
    private const string AdminEmail = "admin.local@yopmail.com";

    [Fact]
    public async Task DirectUrlAccess_ByCoach_RedirectsAway()
    {
        // Arrange : l'Entraîneur a perdu gerer_utilisateurs (issue #179) — jamais d'accès à l'écran Membres.
        var page = await fixture.LoginAsync(CoachEmail);
        try
        {
            // Act
            await page.GotoAsync($"{TrainingScreenFixture.BaseUrl}/membres");

            // Assert : la garde redirige après un appel de permission asynchrone — `.app-shell` est
            // déjà affiché avant, attendre la navigation elle-même évite une course.
            await page.WaitForURLAsync(url => !url.Contains("/membres"));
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
        var userId = await CreateMemberViaInscrireAsync(page, $"membre-{Guid.NewGuid():N}@example.com", displayName, "Bénévole");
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

            // Act : SM, la seule Équipe peuplée par supabase/seed.sql (une Équipe vide n'affiche pas de tableau).
            await select.SelectOptionAsync(new SelectOptionValue { Label = "SM" });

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

    [Fact]
    public async Task Inscrire_ButtonExpandsForm_CreatesAtomicallyWithGlobalRole()
    {
        // Arrange : parcours Inscrire (résolution #175 Variante D, issue #181) — un seul appel
        // atomique create-user, ici avec le seul Rôle global Bénévole (pas d'Équipe à cocher).
        var page = await fixture.LoginAsync(AdminEmail);
        var displayName = $"Recrue {Guid.NewGuid():N}";
        var email = $"membre-{Guid.NewGuid():N}@example.com";
        Guid? userId = null;
        try
        {
            await OpenMembersListAsync(page);

            // Act
            await page.Locator(".members-inscrire-button").ClickAsync();
            await page.Locator(".member-wizard-form input[type=email]").FillAsync(email);
            await page.Locator(".member-wizard-form input[type=text]").FillAsync(displayName);
            await page.Locator(".member-role-chips button:has-text('Bénévole')").ClickAsync();
            await page.Locator(".member-wizard-form button:has-text(\"Créer l'Inscription\")").ClickAsync();
            await page.Locator(".member-wizard-btn-primary").ClickAsync();

            // Assert : de retour sur la liste, le Membre créé porte bien le badge Bénévole.
            var row = page.Locator($"tr:has-text('{displayName}')");
            await Assertions.Expect(row).ToBeVisibleAsync();
            await Assertions.Expect(row.Locator(".admin-badge:has-text('Bénévole')")).ToBeVisibleAsync();

            userId = await fixture.ResolveUserIdByEmailAsync(page, email);
        }
        finally
        {
            if (userId is { } id)
            {
                await fixture.DeleteUserAsync(page, id);
            }

            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task Inscrire_SubmitWithoutAnyRole_ShowsGroupedErrorAndKeepsInput()
    {
        // Arrange : validation groupée à la soumission (résolution #175) — aucun Rôle coché.
        var page = await fixture.LoginAsync(AdminEmail);
        var displayName = $"Recrue {Guid.NewGuid():N}";
        try
        {
            await OpenMembersListAsync(page);
            await page.Locator(".members-inscrire-button").ClickAsync();
            await page.Locator(".member-wizard-form input[type=email]").FillAsync("membre@example.test");
            await page.Locator(".member-wizard-form input[type=text]").FillAsync(displayName);

            // Act
            await page.Locator(".member-wizard-form button:has-text(\"Créer l'Inscription\")").ClickAsync();

            // Assert : bandeau d'erreurs, saisie conservée (pas de récapitulatif atteint).
            await Assertions.Expect(page.Locator(".member-wizard-error-banner")).ToContainTextAsync("Coche au moins un Rôle.");
            await Assertions.Expect(page.Locator(".member-wizard-form input[type=text]")).ToHaveValueAsync(displayName);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task FicheMembre_NameLink_OpensEditFormWithExistingRoles()
    {
        // Arrange
        var page = await fixture.LoginAsync(AdminEmail);
        var displayName = $"Recrue {Guid.NewGuid():N}";
        var userId = await CreateMemberViaInscrireAsync(page, $"membre-{Guid.NewGuid():N}@example.com", displayName, "Bénévole");
        try
        {
            await OpenMembersListAsync(page);

            // Act
            await page.Locator($".members-list-name-link:has-text('{displayName}')").ClickAsync();

            // Assert : le formulaire s'ouvre pré-rempli avec le nom et le Rôle Bénévole déjà coché.
            await Assertions.Expect(page.Locator(".member-wizard-form input[type=text]")).ToHaveValueAsync(displayName);
            await Assertions.Expect(page.Locator(".member-role-chips button:has-text('Bénévole')")).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("active"));
        }
        finally
        {
            await fixture.DeleteUserAsync(page, userId);
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task FicheMembre_RemoveGlobalRole_PersistsAfterReturnToList()
    {
        // Arrange : retrait d'un Rôle global (écriture directe sur user_role, issue #179/#181).
        var page = await fixture.LoginAsync(AdminEmail);
        var displayName = $"Recrue {Guid.NewGuid():N}";
        var userId = await CreateMemberViaInscrireAsync(page, $"membre-{Guid.NewGuid():N}@example.com", displayName, "Bénévole");
        try
        {
            await OpenMembersListAsync(page);
            await page.Locator($".members-list-name-link:has-text('{displayName}')").ClickAsync();

            // Act : décoche Bénévole, coche Responsable à la place — passe par le récapitulatif.
            await page.Locator(".member-role-chips button:has-text('Bénévole')").ClickAsync();
            await page.Locator(".member-role-chips button:has-text('Responsable')").ClickAsync();
            await page.Locator(".member-wizard-form button:has-text('Enregistrer les modifications')").ClickAsync();
            await page.Locator(".member-wizard-btn-primary").ClickAsync();
            await page.Locator(".member-wizard-return-link").ClickAsync();

            // Assert : de retour sur la liste, le badge reflète le nouveau Rôle.
            var row = page.Locator($"tr:has-text('{displayName}')");
            await Assertions.Expect(row.Locator(".admin-badge:has-text('Responsable')")).ToBeVisibleAsync();
            await Assertions.Expect(row.Locator(".admin-badge:has-text('Bénévole')")).Not.ToBeVisibleAsync();
        }
        finally
        {
            await fixture.DeleteUserAsync(page, userId);
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task FicheMembre_ToggleBlocked_SavesImmediatelyWithoutReview()
    {
        // Arrange : le Blocage reste hors du formulaire/récapitulatif — sauvegarde immédiate
        // (résolution #177), contrairement au nom affiché et aux Rôles.
        var page = await fixture.LoginAsync(AdminEmail);
        var displayName = $"Recrue {Guid.NewGuid():N}";
        var userId = await CreateMemberViaInscrireAsync(page, $"membre-{Guid.NewGuid():N}@example.com", displayName, "Bénévole");
        try
        {
            await OpenMembersListAsync(page);
            await page.Locator($".members-list-name-link:has-text('{displayName}')").ClickAsync();

            // Act
            await page.Locator(".member-block-section button.block-toggle").ClickAsync();

            // Assert : label basculé tout de suite, sans passer par Confirmer.
            await Assertions.Expect(page.Locator(".member-block-section button.block-toggle:has-text('Débloquer')")).ToBeVisibleAsync();
        }
        finally
        {
            await fixture.DeleteUserAsync(page, userId);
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
    /// Crée un Utilisateur via le parcours Inscrire (issue #181) avec un unique Rôle global
    /// (Bénévole/Responsable, pas d'Équipe à cocher), laisse la page sur la liste rechargée.
    /// Retourne son id, résolu via <see cref="TrainingScreenFixture.ResolveUserIdByEmailAsync"/> (la
    /// liste Membres n'expose pas <c>data-user-id</c> par ligne).
    /// </summary>
    private async Task<Guid> CreateMemberViaInscrireAsync(IPage page, string email, string displayName, string globalRoleLabel)
    {
        await OpenMembersListAsync(page);
        await page.Locator(".members-inscrire-button").ClickAsync();
        await page.Locator(".member-wizard-form input[type=email]").FillAsync(email);
        await page.Locator(".member-wizard-form input[type=text]").FillAsync(displayName);
        await page.Locator($".member-role-chips button:has-text('{globalRoleLabel}')").ClickAsync();
        await page.Locator(".member-wizard-form button:has-text(\"Créer l'Inscription\")").ClickAsync();
        await page.Locator(".member-wizard-btn-primary").ClickAsync();

        var row = page.Locator($"tr:has-text('{displayName}')");
        await Assertions.Expect(row).ToBeVisibleAsync();
        return await fixture.ResolveUserIdByEmailAsync(page, email);
    }
}

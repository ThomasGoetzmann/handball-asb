using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static HandballAsb.Web.PlaywrightTests.UiSteps;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// UI écran Membres (issue #180, liste en lecture seule ; issue #181, parcours Inscrire
/// et fiche Membre), contre le Supabase local — compte fixture `admin.local@yopmail.com` (Admin),
/// issu de supabase/seed.sql. Remplace l'écran Équipe (`/equipes`,
/// retiré — issue #182). Le Membre créé via Inscrire est supprimé ensuite via
/// `delete-user` (finally) — jamais de suppression physique dans l'app réelle (CONTEXT.md), mais un
/// fixture de test n'a pas vocation à persister.
/// </summary>
[Collection(BackendFixtureCollection.Name)]
public sealed class MembersListScreenTests(TrainingScreenFixture fixture)
{
    private const string AdminEmail = "admin.local@yopmail.com";

    [Fact]
    public async Task AdminFiltreLaListeParEquipe_LesColonnesSAdaptent()
    {
        // Arrange
        var page = await fixture.LoginAsync(AdminEmail);
        try
        {
            await OpenMembersListAsync(page);
            var select = page.Locator(".members-list-team-filter select");

            // Assert : accès direct par URL.
            await Assertions.Expect(page.Locator(".members-table")).ToBeVisibleAsync();

            // Act : SM, la seule Équipe peuplée par supabase/seed.sql (une Équipe vide n'affiche pas de tableau).
            await select.SelectOptionAsync(new SelectOptionValue { Label = "SM" });

            // Assert : plus de colonne "Équipes" résumée, mais les 2 colonnes Joueur/Entraîneur (variante D, issue #176).
            await AssertColumnsAsync(page, teams: false, joueur: true, entraineur: true);

            // Act : entrée dédiée aux Membres sans aucune Équipe (issue #180/#176).
            await select.SelectOptionAsync("unassigned");

            // Assert : ni colonne "Équipes", ni colonnes Joueur/Entraîneur — toujours vide pour eux par définition.
            await AssertColumnsAsync(page, teams: false, joueur: false, entraineur: false);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task AdminInscritUnMembre_PuisModifieSesRolesEtLeBloque()
    {
        // Arrange : parcours Inscrire (résolution #175 Variante D, issue #181) — un seul appel
        // atomique create-user, ici avec le seul Rôle global Bénévole (pas d'Équipe à cocher).
        var page = await fixture.LoginAsync(AdminEmail);
        var displayName = $"Recrue {Guid.NewGuid():N}";
        var row = page.Locator($"tr:has-text('{displayName}')");
        Guid? userId = null;
        try
        {
            // Act
            userId = await InscrireAsync(fixture, page, $"membre-{Guid.NewGuid():N}@example.com", displayName, "Bénévole");

            // Assert : de retour sur la liste, le Membre créé porte bien le badge Bénévole.
            await Assertions.Expect(row.Locator(".admin-badge:has-text('Bénévole')")).ToBeVisibleAsync();

            // Act : fiche Membre via le lien du nom.
            await page.Locator($".members-list-name-link:has-text('{displayName}')").ClickAsync();

            // Assert : le formulaire s'ouvre pré-rempli avec le nom et le Rôle Bénévole déjà coché.
            await AssertMemberFormAsync(page, displayName, activeRole: "Bénévole");

            // Act : retrait d'un Rôle global (écriture directe sur user_role, issue #179/#181) —
            // décoche Bénévole, coche Responsable à la place, passe par le récapitulatif.
            await page.Locator(".member-role-chips button:has-text('Bénévole')").ClickAsync();
            await page.Locator(".member-role-chips button:has-text('Responsable')").ClickAsync();
            await page.Locator(".member-wizard-form button:has-text('Enregistrer les modifications')").ClickAsync();
            await page.Locator(".member-wizard-btn-primary").ClickAsync();
            await page.Locator(".member-wizard-return-link").ClickAsync();

            // Assert : de retour sur la liste, le badge reflète le nouveau Rôle.
            await AssertGlobalRoleBadgeAsync(row, shown: "Responsable", hidden: "Bénévole");

            // Act : le Blocage reste hors du formulaire/récapitulatif — sauvegarde immédiate
            // (résolution #177), contrairement au nom affiché et aux Rôles.
            await page.Locator($".members-list-name-link:has-text('{displayName}')").ClickAsync();
            await page.Locator(".member-block-section button.block-toggle").ClickAsync();

            // Assert : label basculé tout de suite, sans passer par Confirmer.
            await Assertions.Expect(page.Locator(".member-block-section button.block-toggle:has-text('Débloquer')")).ToBeVisibleAsync();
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

    /// <summary>Assertion unique sur les en-têtes de colonnes du tableau des Membres.</summary>
    private static async Task AssertColumnsAsync(IPage page, bool teams, bool joueur, bool entraineur)
    {
        await AssertVisibilityAsync(page.Locator(".members-table th:has-text('Équipes')"), teams);
        await AssertVisibilityAsync(page.Locator(".members-table th:has-text('Joueur')"), joueur);
        await AssertVisibilityAsync(page.Locator(".members-table th:has-text('Entraîneur')"), entraineur);
    }

    private static async Task AssertVisibilityAsync(ILocator locator, bool visible)
    {
        if (visible)
        {
            await Assertions.Expect(locator).ToBeVisibleAsync();
        }
        else
        {
            await Assertions.Expect(locator).Not.ToBeVisibleAsync();
        }
    }

    private static async Task AssertMemberFormAsync(IPage page, string displayName, string activeRole)
    {
        await Assertions.Expect(page.Locator(".member-wizard-form input[type=text]")).ToHaveValueAsync(displayName);
        await Assertions.Expect(page.Locator($".member-role-chips button:has-text('{activeRole}')")).ToHaveClassAsync(new Regex("active"));
    }

    private static async Task AssertGlobalRoleBadgeAsync(ILocator row, string shown, string hidden)
    {
        await Assertions.Expect(row.Locator($".admin-badge:has-text('{shown}')")).ToBeVisibleAsync();
        await Assertions.Expect(row.Locator($".admin-badge:has-text('{hidden}')")).Not.ToBeVisibleAsync();
    }
}

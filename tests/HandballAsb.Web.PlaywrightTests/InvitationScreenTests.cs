using Microsoft.Playwright;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// UI Invitation (issue #26, spec §5.1/§5.3), contre le vrai projet Supabase — compte fixture
/// `entraineur@yopmail.com`, déjà en base. Chaque test crée une Invitation sur un email jetable
/// unique (jamais réutilisé, jamais réclamé par une vraie connexion) : pas de conflit entre runs,
/// et pas de nettoyage nécessaire — révoquer ne supprime jamais la ligne (spec §5, CONTEXT.md).
/// </summary>
[Collection(BackendFixtureCollection.Name)]
public sealed class InvitationScreenTests(TrainingScreenFixture fixture)
{
    private const string CoachEmail = "entraineur@yopmail.com";
    private const string PlayerEmail = "joueur@yopmail.com";

    [Fact]
    public async Task SettingsGear_InviteItemOnlyForCoach()
    {
        // Arrange / Act
        var coachPage = await fixture.LoginAsync(CoachEmail);
        var playerPage = await fixture.LoginAsync(PlayerEmail);
        try
        {
            await coachPage.Locator("button.gear-button").ClickAsync();
            await playerPage.Locator("button.gear-button").ClickAsync();

            // Assert
            await Assertions.Expect(coachPage.Locator(".settings-menu button:has-text('Inviter')")).ToBeVisibleAsync();
            await Assertions.Expect(playerPage.Locator(".settings-menu button:has-text('Inviter')")).Not.ToBeVisibleAsync();
        }
        finally
        {
            await coachPage.Context.CloseAsync();
            await playerPage.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task CreateInvitation_WithTwoTeamRolePairs_ShowsLinkAndListsBothRows()
    {
        // Arrange
        var page = await fixture.LoginAsync(CoachEmail);
        var email = $"invite-{Guid.NewGuid():N}@example.com";
        try
        {
            // Act : un couple Équipe/Rôle par défaut (Joueur), + un second (Entraîneur) —
            // spec §5.1 : "une Invitation pour deux couples crée deux lignes".
            await CreateInvitationAsync(page, email, secondRole: "coach");

            // Assert : lien affiché, prêt à copier (celui de la première ligne, spec §5.1 étape 3).
            await Assertions.Expect(page.Locator(".invitation-form input[readonly]")).ToBeVisibleAsync();

            // Assert : les deux lignes apparaissent dans la liste des Invitations en attente.
            var rows = page.Locator($".invitation-row:has-text('{email}')");
            await Assertions.Expect(rows).ToHaveCountAsync(2);
            await Assertions.Expect(rows.Filter(new LocatorFilterOptions { HasText = "Joueur" })).ToBeVisibleAsync();
            await Assertions.Expect(rows.Filter(new LocatorFilterOptions { HasText = "Entraîneur" })).ToBeVisibleAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task GenerateLink_ThenCopy_TogglesButtonToConfirmation()
    {
        // Arrange : la ligne Entraîneur n'a pas de lien pré-généré (seule la première ligne créée
        // en a un, spec §5.1 étape 3) — sert ici à exercer le renvoi manuel depuis la liste (spec §5.3).
        var page = await fixture.LoginAsync(CoachEmail);
        var email = $"invite-{Guid.NewGuid():N}@example.com";
        try
        {
            // navigator.clipboard.writeText (BrowserInterop.CopyToClipboardAsync) exige la permission
            // "clipboard-write" et un document au premier plan — ni l'un ni l'autre par défaut
            // sous Playwright/CDP, contrairement à un vrai navigateur piloté par une personne.
            await page.Context.GrantPermissionsAsync(["clipboard-write"]);
            await page.BringToFrontAsync();

            await CreateInvitationAsync(page, email, secondRole: "coach");
            var row = page.Locator($".invitation-row:has-text('{email}')").Filter(new LocatorFilterOptions { HasText = "Entraîneur" });

            // Act
            await row.Locator("button:has-text('Générer le lien')").ClickAsync();

            // Assert
            var copyButton = row.Locator("button:has-text('Copier le lien')");
            await Assertions.Expect(copyButton).ToBeVisibleAsync();

            // Act
            await copyButton.ClickAsync();

            // Assert
            await Assertions.Expect(row.Locator("button:has-text('Copié !')")).ToBeVisibleAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task Revoke_RemovesInvitationFromPendingList()
    {
        // Arrange
        var page = await fixture.LoginAsync(CoachEmail);
        var email = $"invite-{Guid.NewGuid():N}@example.com";
        try
        {
            await CreateInvitationAsync(page, email);
            var row = page.Locator($".invitation-row:has-text('{email}')");

            // Act
            await row.Locator("button.revoke").ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator($".invitation-row:has-text('{email}')")).Not.ToBeVisibleAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    /// <summary>
    /// Ouvre le panneau et crée une Invitation Joueur pour <paramref name="email"/>,
    /// avec un second couple Équipe/Rôle (<paramref name="secondRole"/>) si fourni.
    /// Laisse la page sur le formulaire, lien affiché.
    /// </summary>
    private static async Task CreateInvitationAsync(IPage page, string email, string? secondRole = null)
    {
        await page.Locator("button.gear-button").ClickAsync();
        await page.Locator(".settings-menu button:has-text('Inviter')").ClickAsync();
        await page.WaitForURLAsync("**/inviter");

        await page.Locator(".invitation-form input[type=email]").FillAsync(email);
        await page.Locator(".invitation-form input[type=text]").FillAsync("Nouvelle Recrue");
        if (secondRole is not null)
        {
            await page.Locator(".invitation-form .add-pair").ClickAsync();
            await page.Locator(".team-role-row").Nth(1).Locator("select").Nth(1).SelectOptionAsync(secondRole);
        }

        await page.Locator(".invitation-form > button:has-text(\"Envoyer l'invitation\")").ClickAsync();
        await Assertions.Expect(page.Locator(".invitation-form input[readonly]")).ToBeVisibleAsync();
    }
}

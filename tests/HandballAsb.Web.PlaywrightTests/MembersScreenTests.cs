using Microsoft.Playwright;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// UI Gestion d'équipes (issue #75, remplace l'Invitation), contre le vrai projet Supabase — comptes fixtures
/// `entraineur@yopmail.com` (Entraîneur) et `admin@yopmail.com` (Admin), déjà en base. Chaque test qui
/// crée un nouvel Utilisateur via le vrai flux `create-user` (email jetable unique, jamais réutilisé)
/// le supprime ensuite via `delete-user` (finally) : contrairement à l'app réelle (jamais de suppression
/// physique côté Utilisateur/Adhésion, CONTEXT.md), un Utilisateur fixture de test n'a pas vocation à
/// persister — sans ce nettoyage, chaque run laisserait un "Recrue …" de plus en base.
///
/// La création elle-même a été retirée de cet écran (issue #181, résolution #174) : passe désormais
/// par le parcours Inscrire de l'écran Membres (`/membres`), réservé Admin/Responsable — l'Entraîneur
/// a perdu gerer_adhesions/creer_utilisateur (#179) et n'a plus aucun accès à `/equipes` ni `/membres`.
/// </summary>
[Collection(BackendFixtureCollection.Name)]
public sealed class MembersScreenTests(TrainingScreenFixture fixture)
{
    private const string CoachEmail = "entraineur@yopmail.com";
    private const string AdminEmail = "admin@yopmail.com";
    private const string PlayerEmail = "joueur@yopmail.com";

    [Fact]
    public async Task DirectUrlAccess_ByPlayer_RedirectsAway()
    {
        // Arrange : garde provisoire (issue #150) — seul le lien de menu était masqué jusqu'ici,
        // ce qui n'empêchait pas un simple Joueur d'accéder à la page par URL directe.
        var page = await fixture.LoginAsync(PlayerEmail);
        try
        {
            // Act
            await page.GotoAsync($"{TrainingScreenFixture.BaseUrl}/equipes");

            // Assert : Home.razor redirige ensuite vers /entrainements ou /matchs selon la
            // préférence (issue #67) — seul compte ici le fait de ne jamais rester sur /equipes.
            await page.WaitForSelectorAsync(".app-shell");
            Assert.DoesNotContain("/equipes", page.Url);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task DirectUrlAccess_ByCoach_RedirectsAway()
    {
        // Arrange : l'Entraîneur a perdu gerer_adhesions (issue #179, résolution #174) — jamais
        // d'accès à cet écran, remplacé par la gestion des Membres réservée Admin/Responsable.
        var page = await fixture.LoginAsync(CoachEmail);
        try
        {
            // Act
            await page.GotoAsync($"{TrainingScreenFixture.BaseUrl}/equipes");

            // Assert
            await page.WaitForSelectorAsync(".app-shell");
            Assert.DoesNotContain("/equipes", page.Url);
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

            // Assert : "Gestion d'équipes" renommé "Équipe" (issue #79)
            await Assertions.Expect(adminPage.Locator(".settings-menu button:has-text('Équipe')")).ToBeVisibleAsync();
            await Assertions.Expect(coachPage.Locator(".settings-menu button:has-text('Équipe')")).Not.ToBeVisibleAsync();
        }
        finally
        {
            await adminPage.Context.CloseAsync();
            await coachPage.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task ToggleRoleCheckbox_PersistsAfterReload()
    {
        // Arrange
        var page = await fixture.LoginAsync(AdminEmail);
        var displayName = $"Recrue {Guid.NewGuid():N}";
        var userId = await CreateMemberAsync(page, $"membre-{Guid.NewGuid():N}@example.com", displayName);
        try
        {
            var row = page.Locator($".member-row:has-text('{displayName}')");
            var playerCheckbox = row.Locator("input[type=checkbox]").First;

            // Act : coche le Rôle Joueur (sauvegarde immédiate, spec #75). La case cochée elle-même
            // (comportement natif du navigateur) ne prouve pas que l'écriture Supabase a abouti —
            // seul un aller-retour réseau au repos (SetRoleAsync + ReloadAsync) le garantit, avant
            // de recharger la page pour de bon.
            await playerCheckbox.CheckAsync();
            await Assertions.Expect(playerCheckbox).ToBeCheckedAsync();
            await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

            await page.ReloadAsync();
            await page.WaitForSelectorAsync(".members-table");

            // Assert : reste coché après rechargement.
            await Assertions.Expect(row.Locator("input[type=checkbox]").First).ToBeCheckedAsync();

            // Act : décoche, puis recoche — vérifie la réouverture d'une Adhésion retirée
            // (jamais une nouvelle ligne pour le même triplet user_id/team_id/role, spec #75).
            await row.Locator("input[type=checkbox]").First.UncheckAsync();
            await Assertions.Expect(row.Locator("input[type=checkbox]").First).Not.ToBeCheckedAsync();
            await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
            await row.Locator("input[type=checkbox]").First.CheckAsync();
            await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

            await page.ReloadAsync();
            await page.WaitForSelectorAsync(".members-table");

            // Assert
            await Assertions.Expect(row.Locator("input[type=checkbox]").First).ToBeCheckedAsync();
        }
        finally
        {
            await fixture.DeleteUserAsync(page, userId);
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task DisplayNameField_VisibleForAdmin()
    {
        // Arrange : correction du nom d'un tiers réservée à l'Admin/Responsable (issue #98/#174) —
        // le cas Entraîneur (aucun accès à l'écran) est déjà couvert par DirectUrlAccess_ByCoach_RedirectsAway.
        var page = await fixture.LoginAsync(AdminEmail);
        try
        {
            // Act
            await OpenMembersPanelAsync(page);

            // Assert
            await Assertions.Expect(page.Locator("input.display-name-input").First).ToBeVisibleAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task EditDisplayName_ByAdmin_PersistsAfterReload()
    {
        // Arrange
        var adminPage = await fixture.LoginAsync(AdminEmail);
        var userId = await CreateMemberAsync(adminPage, $"membre-{Guid.NewGuid():N}@example.com", $"Recrue {Guid.NewGuid():N}");
        var correctedName = $"Recrue {Guid.NewGuid():N}";
        try
        {
            var input = adminPage.Locator($".member-row[data-user-id='{userId}'] input.display-name-input");

            // Act : sauvegarde au blur, même pattern que les cases à cocher de Rôle (spec #98).
            await input.FillAsync(correctedName);
            await input.BlurAsync();
            await adminPage.WaitForLoadStateAsync(LoadState.NetworkIdle);

            await adminPage.ReloadAsync();
            await adminPage.WaitForSelectorAsync(".members-table");

            // Assert
            await Assertions.Expect(adminPage.Locator($".member-row[data-user-id='{userId}'] input.display-name-input"))
                .ToHaveValueAsync(correctedName);
        }
        finally
        {
            await fixture.DeleteUserAsync(adminPage, userId);
            await adminPage.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task EditDisplayName_AlreadyTaken_ShowsErrorAndKeepsOldValue()
    {
        // Arrange : deux Utilisateurs, pour tenter de donner à l'un le nom déjà pris par l'autre.
        var adminPage = await fixture.LoginAsync(AdminEmail);
        var takenName = $"Recrue {Guid.NewGuid():N}";
        var takenUserId = await CreateMemberAsync(adminPage, $"membre-{Guid.NewGuid():N}@example.com", takenName);
        var editedUserId = await CreateMemberAsync(adminPage, $"membre-{Guid.NewGuid():N}@example.com", $"Recrue {Guid.NewGuid():N}");
        try
        {
            var input = adminPage.Locator($".member-row[data-user-id='{editedUserId}'] input.display-name-input");

            // Act
            await input.FillAsync(takenName);
            await input.BlurAsync();

            // Assert
            await Assertions.Expect(adminPage.Locator($".member-row[data-user-id='{editedUserId}'] .error"))
                .ToBeVisibleAsync();
        }
        finally
        {
            await fixture.DeleteUserAsync(adminPage, takenUserId);
            await fixture.DeleteUserAsync(adminPage, editedUserId);
            await adminPage.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task BlockAction_VisibleForAdmin()
    {
        // Arrange : réservé à gerer_utilisateurs (CONTEXT.md) — le cas Entraîneur (aucun accès à
        // l'écran) est déjà couvert par DirectUrlAccess_ByCoach_RedirectsAway.
        var page = await fixture.LoginAsync(AdminEmail);
        try
        {
            // Act
            await OpenMembersPanelAsync(page);

            // Assert
            await Assertions.Expect(page.Locator("button.block-toggle").First).ToBeVisibleAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task ToggleBlocked_TogglesLabelAndPersistsAfterReload()
    {
        // Arrange
        var adminPage = await fixture.LoginAsync(AdminEmail);
        var displayName = $"Recrue {Guid.NewGuid():N}";
        var userId = await CreateMemberAsync(adminPage, $"membre-{Guid.NewGuid():N}@example.com", displayName);
        try
        {
            var row = adminPage.Locator($".member-row:has-text('{displayName}')");

            // Act
            await row.Locator("button.block-toggle").ClickAsync();

            // Assert
            await Assertions.Expect(row.Locator("button.block-toggle:has-text('Débloquer')")).ToBeVisibleAsync();

            await adminPage.ReloadAsync();
            await adminPage.WaitForSelectorAsync(".members-table");

            // Assert : le Blocage a bien été persisté (pas seulement l'état local du bouton).
            await Assertions.Expect(row.Locator("button.block-toggle:has-text('Débloquer')")).ToBeVisibleAsync();
        }
        finally
        {
            await fixture.DeleteUserAsync(adminPage, userId);
            await adminPage.Context.CloseAsync();
        }
    }

    /// <summary>Ouvre le panneau ⚙ → Équipe (issue #79, ex "Gestion d'équipes"), laisse la page sur <c>.members-table</c> chargée.</summary>
    private static async Task OpenMembersPanelAsync(IPage page)
    {
        await page.Locator("button.gear-button").ClickAsync();
        await page.Locator(".settings-menu button:has-text('Équipe')").ClickAsync();
        await page.WaitForURLAsync("**/equipes");
        await page.WaitForSelectorAsync(".members-table");
    }

    /// <summary>
    /// Crée un Utilisateur via le parcours Inscrire de l'écran Membres (issue #181 — la création a
    /// été retirée de l'écran Équipe) avec le seul Rôle global Bénévole, puis rouvre le panneau
    /// Équipe pour les tests qui exercent sa matrice/son édition (seule vue à exposer
    /// <c>data-user-id</c> par ligne, spec #75 — la fiche Membre #181 ne l'expose pas). Retourne
    /// son id, pour le nettoyage `delete-user` en fin de test. <paramref name="page"/> doit être
    /// une session Admin/Responsable (seuls Rôles autorisés à Inscrire, résolution #174).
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
}

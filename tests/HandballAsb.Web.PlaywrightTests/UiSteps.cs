using Microsoft.Playwright;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// Étapes d'interface partagées par plusieurs parcours : navigation par onglet, Réponses sur une
/// carte Entraînement/Match (même composant de Réponse), création d'un Utilisateur via Inscrire.
/// </summary>
internal static class UiSteps
{
    /// <summary>Ouvre un onglet de la barre du bas ("Entraînement" ou "Match") et attend la liste.</summary>
    public static async Task<IPage> OpenTabAsync(IPage page, string tabLabel, string urlSegment)
    {
        await page.Locator($".tab-bar a:has-text('{tabLabel}')").ClickAsync();
        await page.WaitForURLAsync($"**/{urlSegment}");
        await page.WaitForSelectorAsync(".card-list, .empty");
        return page;
    }

    public static async Task OpenSettingsEntryAsync(IPage page, string entryLabel)
    {
        await page.Locator("button.gear-button").ClickAsync();
        await page.Locator($".settings-menu button:has-text('{entryLabel}')").ClickAsync();
    }

    /// <summary>
    /// Fige une carte par son jour (`data-date`) :
    /// le locator reste sur la même carte même si la liste se recharge ou qu'une carte s'insère avant.
    /// </summary>
    public static async Task<ILocator> PinByDateAsync(IPage page, ILocator card)
    {
        var date = await card.GetAttributeAsync("data-date")
            ?? throw new InvalidOperationException("Carte sans data-date (Match non daté ?).");
        return page.Locator($".card[data-date='{date}']");
    }

    /// <summary>Annule une Réponse déjà présente sur la carte, pour repartir d'un état connu.</summary>
    public static async Task EnsureUnansweredAsync(ILocator card)
    {
        // Attend la fin du chargement de la carte, avec ou sans Réponse, avant de regarder laquelle.
        await Assertions.Expect(card.Locator("button.btn-present, button[title=\"Annuler ma réponse\"]").First).ToBeVisibleAsync();
        await CancelResponseIfAnyAsync(card);
    }

    /// <summary>
    /// Attend le retour à l'état "sans réponse" avant de rendre la main : ClickAsync ne garantit
    /// que le dispatch DOM, pas la fin du DELETE + rechargement en arrière-plan — sinon le contexte
    /// se ferme avant l'annulation et laisse une Réponse fantôme pour le prochain run.
    /// </summary>
    public static async Task CancelResponseIfAnyAsync(ILocator card)
    {
        if (await card.Locator("button[title=\"Annuler ma réponse\"]").CountAsync() > 0)
        {
            await card.Locator("button[title=\"Annuler ma réponse\"]").ClickAsync();
            await Assertions.Expect(card.Locator("button.btn-present")).ToBeVisibleAsync();
        }
    }

    /// <summary>
    /// Assertion unique (TESTING_GUIDELINES.md) pour une carte répondue :
    /// libellé de Réponse et roster présent/absent/sans réponse, vérifiés ensemble.
    /// </summary>
    public static async Task AssertRespondedAsync(ILocator card, string expectedResponse, int present, int absent)
    {
        await Assertions.Expect(card.Locator(".responded-row")).ToContainTextAsync($"Répondu :\n{expectedResponse}");
        await AssertRosterAsync(card, present, absent);
    }

    /// <summary>Assertion unique pour une carte sans réponse : boutons visibles et roster vide.</summary>
    public static async Task AssertUnansweredAsync(ILocator card)
    {
        await Assertions.Expect(card.Locator("button.btn-present")).ToBeVisibleAsync();
        await AssertRosterAsync(card, present: 0, absent: 0);
    }

    /// <summary>Bouton d'un sélecteur de chips (Équipe, Compétition), par son libellé exact.</summary>
    public static ILocator Chip(IPage page, string selectorClass, string label) =>
        page.Locator(selectorClass).GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = label, Exact = true });

    /// <summary>
    /// Crée un Utilisateur via le parcours Inscrire (écran Membres, issue #181) en un seul appel
    /// atomique : le Rôle donné (global, ou Entraîneur avec une Adhésion par Équipe de
    /// <paramref name="teamNames"/>). Laisse la page sur la liste rechargée et retourne l'id,
    /// résolu via <see cref="TrainingScreenFixture.ResolveUserIdByEmailAsync"/> (l'écran Membres
    /// n'expose pas <c>data-user-id</c> par ligne).
    /// </summary>
    public static async Task<Guid> InscrireAsync(
        TrainingScreenFixture fixture, IPage page, string email, string displayName, string roleLabel, params string[] teamNames)
    {
        await OpenMembersListAsync(page);
        await page.Locator(".members-inscrire-button").ClickAsync();
        await page.Locator(".member-wizard-form input[type=email]").FillAsync(email);
        await page.Locator(".member-wizard-form input[type=text]").FillAsync(displayName);
        await page.Locator($".member-role-chips button:has-text('{roleLabel}')").ClickAsync();
        foreach (var teamName in teamNames)
        {
            await page.Locator(".member-role-accordion .member-role-chips button", new PageLocatorOptions { HasTextString = teamName }).ClickAsync();
        }
        await page.Locator(".member-wizard-form button:has-text(\"Créer l'Inscription\")").ClickAsync();
        await page.Locator(".member-wizard-btn-primary").ClickAsync();

        await Assertions.Expect(page.Locator($"tr:has-text('{displayName}')")).ToBeVisibleAsync();
        return await fixture.ResolveUserIdByEmailAsync(page, email);
    }

    /// <summary>Ouvre `/membres` directement, laisse la page sur la recherche/le tableau chargés.</summary>
    public static async Task OpenMembersListAsync(IPage page)
    {
        await page.GotoAsync($"{TrainingScreenFixture.BaseUrl}/membres");
        await page.WaitForSelectorAsync(".members-list-search-bar");
    }

    // L'Entraîneur ne figure pas dans le roster : le reste des Joueurs de SM est "sans réponse".
    private static async Task AssertRosterAsync(ILocator card, int present, int absent)
    {
        var summary = card.Locator(".summary-line");
        await Assertions.Expect(summary).ToContainTextAsync($"{present} présent");
        await Assertions.Expect(summary).ToContainTextAsync($"{absent} absent");
        await Assertions.Expect(summary).ToContainTextAsync($"{TrainingScreenFixture.SmPlayerCount - present - absent} sans réponse");
    }
}

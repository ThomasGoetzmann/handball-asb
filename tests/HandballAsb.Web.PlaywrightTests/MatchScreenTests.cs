using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// Écran Match (issue #22), contre le Supabase local — comptes fixtures
/// `joueur01.local@yopmail.com` et `entraineur.local@yopmail.com`, données de supabase/seed.sql
/// (migration `seed_matches_paris_time`, pas encore le scraper #23) : 3 Matchs datés
/// (indices 0-2) puis 1 Match sans date encore fixée (indice 3).
/// Backend réel et partagé, sans reset entre les runs — même précaution que
/// <see cref="TrainingScreenTests"/> : chaque test qui écrit une Réponse revient à l'état
/// "sans réponse" avant de commencer et en `finally`.
/// </summary>
[Collection(BackendFixtureCollection.Name)]
public sealed class MatchScreenTests(TrainingScreenFixture fixture)
{
    private const string PlayerEmail = "joueur01.local@yopmail.com";
    private const string CoachEmail = "entraineur.local@yopmail.com";

    [Fact]
    public async Task RespondPresent_PersistsAfterFullReload()
    {
        // Arrange
        var page = await NavigateToMatchesAsync(await fixture.LoginAsync(PlayerEmail));
        try
        {
            var card = await EnsureUnansweredAsync(page, cardIndex: 0);

            // Act
            await card.Locator("button.btn-present").ClickAsync();

            // Assert
            await AssertDatedCardStateAsync(page, cardIndex: 0, expectedResponse: "Présent", present: 1, absent: 0, unknown: TrainingScreenFixture.SmPlayerCount - 1);

            // Act
            await page.ReloadAsync();
            await NavigateToMatchesAsync(page);

            // Assert
            await AssertDatedCardStateAsync(page, cardIndex: 0, expectedResponse: "Présent", present: 1, absent: 0, unknown: TrainingScreenFixture.SmPlayerCount - 1);
        }
        finally
        {
            await CancelResponseIfAnyAsync(page, cardIndex: 0);
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task ChangeResponse_UpdatesCardAndRoster()
    {
        // Arrange
        var page = await NavigateToMatchesAsync(await fixture.LoginAsync(PlayerEmail));
        try
        {
            var card = await EnsureUnansweredAsync(page, cardIndex: 1);

            // Act
            await card.Locator("button.btn-absent").ClickAsync();

            // Assert
            await AssertDatedCardStateAsync(page, cardIndex: 1, expectedResponse: "Absent", present: 0, absent: 1, unknown: TrainingScreenFixture.SmPlayerCount - 1);

            // Act : change d'avis via le crayon.
            card = GetCard(page, 1);
            await card.Locator("button[title=\"Modifier ma réponse\"]").ClickAsync();
            await card.Locator("button.btn-present").ClickAsync();

            // Assert
            await AssertDatedCardStateAsync(page, cardIndex: 1, expectedResponse: "Présent", present: 1, absent: 0, unknown: TrainingScreenFixture.SmPlayerCount - 1);
        }
        finally
        {
            await CancelResponseIfAnyAsync(page, cardIndex: 1);
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task CancelResponse_RevertsToUnanswered()
    {
        // Arrange
        var page = await NavigateToMatchesAsync(await fixture.LoginAsync(PlayerEmail));
        try
        {
            var card = await EnsureUnansweredAsync(page, cardIndex: 2);

            // Act
            await card.Locator("button.btn-present").ClickAsync();

            // Assert
            await AssertDatedCardStateAsync(page, cardIndex: 2, expectedResponse: "Présent", present: 1, absent: 0, unknown: TrainingScreenFixture.SmPlayerCount - 1);

            // Act
            card = GetCard(page, 2);
            await card.Locator("button[title=\"Annuler ma réponse\"]").ClickAsync();

            // Assert
            await Assertions.Expect(GetCard(page, 2).Locator("button.btn-present")).ToBeVisibleAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task RespondButtons_HiddenForCoachOnly()
    {
        // Arrange : le Joueur sert de référence — boutons visibles pour lui,
        // sur une carte sans réponse (EnsureUnansweredAsync le vérifie déjà).
        var coachPage = await NavigateToMatchesAsync(await fixture.LoginAsync(CoachEmail));
        var playerPage = await NavigateToMatchesAsync(await fixture.LoginAsync(PlayerEmail));
        try
        {
            await EnsureUnansweredAsync(playerPage, cardIndex: 0);

            // Assert : l'Entraîneur (sans Adhésion Joueur) ne les voit pas.
            await Assertions.Expect(GetCard(coachPage, 0).Locator("button.btn-present")).Not.ToBeVisibleAsync();
        }
        finally
        {
            await CancelResponseIfAnyAsync(playerPage, cardIndex: 0);
            await coachPage.Context.CloseAsync();
            await playerPage.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task UndatedMatch_HasNoDateAndNoRespondButtons()
    {
        // Arrange / Act
        var page = await NavigateToMatchesAsync(await fixture.LoginAsync(PlayerEmail));
        try
        {
            var card = GetCard(page, 3);

            // Assert : pas encore un Rdv (CONTEXT.md) — pas de chevron, pas de Réponses sollicitées.
            await Assertions.Expect(card.Locator(".when-date")).ToContainTextAsync("Date à confirmer");
            await Assertions.Expect(card.Locator("button.chevron")).Not.ToBeVisibleAsync();
            await Assertions.Expect(card.Locator("button.btn-present")).Not.ToBeVisibleAsync();
            await Assertions.Expect(card.Locator(".summary-line")).Not.ToBeVisibleAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    private static async Task<IPage> NavigateToMatchesAsync(IPage page)
    {
        await page.Locator(".tab-bar a:has-text('Match')").ClickAsync();
        await page.WaitForURLAsync("**/matchs");
        await page.WaitForSelectorAsync(".card-list, .empty");
        return page;
    }

    private static ILocator GetCard(IPage page, int cardIndex) => page.Locator(".card").Nth(cardIndex);

    /// <summary>Annule une Réponse déjà présente sur la carte, pour repartir d'un état connu.</summary>
    private static async Task<ILocator> EnsureUnansweredAsync(IPage page, int cardIndex)
    {
        var card = GetCard(page, cardIndex);
        if (await card.Locator("button[title=\"Annuler ma réponse\"]").CountAsync() > 0)
        {
            await card.Locator("button[title=\"Annuler ma réponse\"]").ClickAsync();
            card = GetCard(page, cardIndex);
        }

        await Assertions.Expect(card.Locator("button.btn-present")).ToBeVisibleAsync();
        return card;
    }

    /// <summary>
    /// Attend le retour à l'état "sans réponse" avant de rendre la main — même précaution que
    /// <see cref="TrainingScreenTests"/> : ClickAsync ne garantit que le dispatch DOM, pas la fin
    /// du DELETE + rechargement en arrière-plan.
    /// </summary>
    private static async Task CancelResponseIfAnyAsync(IPage page, int cardIndex)
    {
        var card = GetCard(page, cardIndex);
        if (await card.Locator("button[title=\"Annuler ma réponse\"]").CountAsync() > 0)
        {
            await card.Locator("button[title=\"Annuler ma réponse\"]").ClickAsync();
            await Assertions.Expect(GetCard(page, cardIndex).Locator("button.btn-present")).ToBeVisibleAsync();
        }
    }

    /// <summary>
    /// Assertion unique (TESTING_GUIDELINES.md) pour une carte Match datée répondue : libellé de
    /// Réponse, roster présent/absent/sans réponse, et les deux champs propres à #22 (pastille de
    /// Compétition, adresse en lien Maps), vérifiés ensemble.
    /// </summary>
    private static async Task AssertDatedCardStateAsync(
        IPage page, int cardIndex, string expectedResponse, int present, int absent, int unknown)
    {
        var card = GetCard(page, cardIndex);
        await Assertions.Expect(card.Locator(".responded-row")).ToContainTextAsync($"Répondu :\n{expectedResponse}");

        var summary = card.Locator(".summary-line");
        await Assertions.Expect(summary).ToContainTextAsync($"{present} présent");
        await Assertions.Expect(summary).ToContainTextAsync($"{absent} absent");
        await Assertions.Expect(summary).ToContainTextAsync($"{unknown} sans réponse");

        await Assertions.Expect(card.Locator(".competition-pill")).ToHaveTextAsync(new Regex("^SM[12]$"));
        await Assertions.Expect(card.Locator(".where a")).ToHaveAttributeAsync("href", new Regex("^https://www\\.google\\.com/maps/search"));
    }
}

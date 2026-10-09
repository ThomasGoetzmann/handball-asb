using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// Écran Entraînement (issue #20), contre le Supabase local —
/// comptes fixtures `joueur01.local@yopmail.com` et `entraineur.local@yopmail.com`, issus de supabase/seed.sql.
/// Backend réel et partagé, sans reset entre les runs : chaque test cible une carte
/// d'indice différent pour rester indépendant des autres, et se remet dans l'état
/// "sans réponse" avant de commencer (`EnsureUnansweredAsync`).
/// </summary>
[Collection(BackendFixtureCollection.Name)]
public sealed class TrainingScreenTests(TrainingScreenFixture fixture)
{
    private const string PlayerEmail = "joueur01.local@yopmail.com";
    private const string CoachEmail = "entraineur.local@yopmail.com";

    [Fact]
    public async Task RespondPresent_MaterializesAndPersistsAfterFullReload()
    {
        // Arrange
        var page = await LoginAndNavigateToTrainingsAsync(fixture, PlayerEmail);
        try
        {
            var card = await EnsureUnansweredAsync(page, cardIndex: 0);

            // Act
            await card.Locator("button.btn-present").ClickAsync();

            // Assert
            await AssertCardStateAsync(page, cardIndex: 0, expectedResponse: "Présent", present: 1, absent: 0, unknown: TrainingScreenFixture.SmPlayerCount - 1);

            // Act : rechargement complet — régression du bug PostgrestDateTimeExtensions
            // (starts_at renvoyé en heure locale, cassant la fusion avec l'occurrence virtuelle).
            await page.ReloadAsync();
            await page.WaitForSelectorAsync(".card-list");

            // Assert
            await AssertCardStateAsync(page, cardIndex: 0, expectedResponse: "Présent", present: 1, absent: 0, unknown: TrainingScreenFixture.SmPlayerCount - 1);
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
        var page = await LoginAndNavigateToTrainingsAsync(fixture, PlayerEmail);
        try
        {
            var card = await EnsureUnansweredAsync(page, cardIndex: 1);

            // Act
            await card.Locator("button.btn-absent").ClickAsync();

            // Assert
            await AssertCardStateAsync(page, cardIndex: 1, expectedResponse: "Absent", present: 0, absent: 1, unknown: TrainingScreenFixture.SmPlayerCount - 1);

            // Act : change d'avis via le crayon.
            card = GetCard(page, 1);
            await card.Locator("button[title=\"Modifier ma réponse\"]").ClickAsync();
            await card.Locator("button.btn-present").ClickAsync();

            // Assert
            await AssertCardStateAsync(page, cardIndex: 1, expectedResponse: "Présent", present: 1, absent: 0, unknown: TrainingScreenFixture.SmPlayerCount - 1);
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
        var page = await LoginAndNavigateToTrainingsAsync(fixture, PlayerEmail);
        try
        {
            var card = await EnsureUnansweredAsync(page, cardIndex: 2);

            // Act
            await card.Locator("button.btn-present").ClickAsync();

            // Assert
            await AssertCardStateAsync(page, cardIndex: 2, expectedResponse: "Présent", present: 1, absent: 0, unknown: TrainingScreenFixture.SmPlayerCount - 1);

            // Act
            card = GetCard(page, 2);
            await card.Locator("button[title=\"Annuler ma réponse\"]").ClickAsync();

            // Assert
            await AssertUnansweredAsync(page, cardIndex: 2, present: 0, absent: 0, unknown: TrainingScreenFixture.SmPlayerCount);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task SettingsGear_VisibleToEveryone_CancellationItemOnlyForCoach()
    {
        // Arrange / Act : icône ⚙ toujours présente (spec §7.1) — Préférences pour tout rôle,
        // "Annuler des Entraînements" réservé à l'Entraîneur/Admin (issue #28).
        var coachPage = await LoginAndNavigateToTrainingsAsync(fixture, CoachEmail);
        var playerPage = await fixture.LoginAsync(PlayerEmail);
        try
        {
            await coachPage.Locator("button.gear-button").ClickAsync();
            await playerPage.Locator("button.gear-button").ClickAsync();

            // Assert
            await Assertions.Expect(coachPage.Locator(".settings-menu button:has-text('Annuler des Entraînements')")).ToBeVisibleAsync();
            await Assertions.Expect(playerPage.Locator(".settings-menu button:has-text('Annuler des Entraînements')")).Not.ToBeVisibleAsync();
        }
        finally
        {
            await coachPage.Context.CloseAsync();
            await playerPage.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task RespondButtons_HiddenForCoachOnly()
    {
        // Arrange : le Joueur sert de référence — boutons visibles pour lui,
        // sur une carte sans réponse (EnsureUnansweredAsync le vérifie déjà).
        var coachPage = await LoginAndNavigateToTrainingsAsync(fixture, CoachEmail);
        var playerPage = await fixture.LoginAsync(PlayerEmail);
        try
        {
            await EnsureUnansweredAsync(playerPage, cardIndex: 4);

            // Assert : l'Entraîneur (sans Adhésion Joueur) ne les voit pas.
            await Assertions.Expect(GetCard(coachPage, 4).Locator("button.btn-present")).Not.ToBeVisibleAsync();
        }
        finally
        {
            await CancelResponseIfAnyAsync(playerPage, cardIndex: 4);
            await coachPage.Context.CloseAsync();
            await playerPage.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task StartDateAfterEndDate_AdjustsEndDate_ButNotWhenStillBefore()
    {
        // Arrange : formulaire ouvert, jamais soumis — aucune écriture en base à nettoyer.
        var page = await fixture.LoginAsync(CoachEmail);
        try
        {
            await OpenCancellationPanelAsync(page);
            var startDate = page.Locator(".cancellation-form .start-date");
            var endDate = page.Locator(".cancellation-form .end-date");
            // Relatives à aujourd'hui : des dates fixes finissent par tomber avant la date de fin par défaut.
            var laterStart = DateTime.Today.AddDays(20).ToString("yyyy-MM-dd");
            var earlierStart = DateTime.Today.AddDays(10).ToString("yyyy-MM-dd");

            // Act : date de début après la date de fin par défaut (aujourd'hui).
            await startDate.FillAsync(laterStart);

            // Assert : la date de fin s'aligne dessus.
            Assert.Equal(laterStart, await endDate.InputValueAsync());

            // Act : nouvelle date de début, toujours avant la date de fin déjà choisie.
            await startDate.FillAsync(earlierStart);

            // Assert : la date de fin n'est pas retouchée.
            Assert.Equal(laterStart, await endDate.InputValueAsync());
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task CreateCancellation_MaterializesAndGraysOutVirtualOccurrence_ThenRestoreBringsItBack()
    {
        // Arrange : occurrence encore virtuelle, loin des indices 0-3 déjà utilisés par les autres
        // tests de cette classe. Une occurrence encore virtuelle ne doit plus purement et simplement
        // disparaître de la liste une fois annulée (régression réelle) : elle doit se matérialiser
        // cancelled=true, pour rester visible, grisée et rétablissable.
        var page = await fixture.LoginAsync(CoachEmail);
        Guid? cancellationId = null;
        try
        {
            var targetDate = NthUpcomingSlotDate(index: 5);

            // LoginAsync n'attend que `.card-list, .empty` (l'un ou l'autre peut apparaître
            // transitoirement avant le chargement réel, ex. AppShell "Aucune Équipe trouvée") :
            // on attend une vraie carte avant de fixer le compte de référence.
            await Assertions.Expect(page.Locator(".card").First).ToBeVisibleAsync();
            var countBefore = await page.Locator(".card").CountAsync();

            // Act
            await OpenCancellationPanelAsync(page);
            await page.Locator(".cancellation-form .start-date").FillAsync(targetDate.ToString("yyyy-MM-dd"));
            await page.Locator(".cancellation-form .end-date").FillAsync(targetDate.ToString("yyyy-MM-dd"));
            await page.Locator(".cancellation-form > button").ClickAsync();

            // Assert : la carte reste présente (comptage inchangé), mais grisée et rétablissable.
            await Assertions.Expect(page.Locator(".card")).ToHaveCountAsync(countBefore);
            await AssertCancelledCardAsync(page, cardIndex: 5);

            cancellationId = await fixture.FindTrainingCancellationIdAsync(page, targetDate, targetDate);

            // Act : rétablissement — seul vrai chemin de retour arrière, la ligne
            // training_cancellation elle-même n'est jamais revérifiée pour un Entraînement
            // déjà matérialisé (voir RestoreTrainingAsync).
            await GetCard(page, 5).Locator("button.restore").ClickAsync();

            // Assert : la carte redevient normale.
            await AssertRestoredCardAsync(page, cardIndex: 5);
        }
        finally
        {
            if (cancellationId is { } id)
            {
                await fixture.DeleteTrainingCancellationAsync(page, id);
            }

            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task QuickCancel_ThenRestore_TogglesCancelledDisplay()
    {
        // Arrange : le Joueur matérialise l'Entraînement (une Réponse) — indice 3, distinct des
        // autres tests de cette classe (0-2 déjà utilisés, 5 par CreateCancellation_...).
        var playerPage = await fixture.LoginAsync(PlayerEmail);
        var coachPage = await LoginAndNavigateToTrainingsAsync(fixture, CoachEmail);
        Guid? cancellationId = null;
        try
        {
            var targetDate = NthUpcomingSlotDate(index: 3);
            var playerCard = await EnsureUnansweredAsync(playerPage, cardIndex: 3);
            await playerCard.Locator("button.btn-present").ClickAsync();
            await AssertCardStateAsync(playerPage, cardIndex: 3, expectedResponse: "Présent", present: 1, absent: 0, unknown: TrainingScreenFixture.SmPlayerCount - 1);

            await coachPage.ReloadAsync();
            await coachPage.WaitForSelectorAsync(".card-list");

            // Act : l'Entraîneur annule cette occurrence via le menu secondaire de la carte (issue #71).
            var card = GetCard(coachPage, 3);
            await card.Locator("button.menu-trigger").ClickAsync();
            await card.Locator("button.menu-item:has-text('Annuler cet Entraînement')").ClickAsync();

            // Assert : carte grisée, repliée, sans boutons Présent/Absent — juste un bouton Rétablir.
            await AssertCancelledCardAsync(coachPage, cardIndex: 3);

            // Act : rétablissement.
            await GetCard(coachPage, 3).Locator("button.restore").ClickAsync();

            // Assert : la carte redevient normale.
            await AssertRestoredCardAsync(coachPage, cardIndex: 3);

            cancellationId = await fixture.FindTrainingCancellationIdAsync(coachPage, targetDate, targetDate);
        }
        finally
        {
            // Nettoyage : la croix crée une ligne training_cancellation, jamais supprimée par le
            // rétablissement (il ne touche que training.cancelled, spec §4 — voir RestoreTrainingAsync).
            if (cancellationId is { } id)
            {
                await fixture.DeleteTrainingCancellationAsync(coachPage, id);
            }

            await CancelResponseIfAnyAsync(playerPage, cardIndex: 3);
            await playerPage.Context.CloseAsync();
            await coachPage.Context.CloseAsync();
        }
    }

    private static async Task OpenCancellationPanelAsync(IPage page)
    {
        await page.Locator("button.gear-button").ClickAsync();
        await page.Locator(".settings-menu button:has-text('Annuler des Entraînements')").ClickAsync();
        await page.WaitForURLAsync("**/annulation-entrainement");
    }

    /// <summary>
    /// Date de la Nième occurrence virtuelle à venir (0 = la plus proche), calculée depuis le
    /// Créneau récurrent seedé (mardi + jeudi 20h00 Paris, issue #18) — même règle que
    /// <c>TrainingService.ComputeOccurrences</c>, dupliquée ici volontairement : ce test ne peut
    /// pas appeler du code interne de HandballAsb.Web depuis ce projet Playwright séparé.
    /// </summary>
    private static DateTime NthUpcomingSlotDate(int index)
    {
        var parisTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");
        var nowParis = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, parisTimeZone);
        DayOfWeek[] slotWeekdays = [DayOfWeek.Tuesday, DayOfWeek.Thursday];

        var found = 0;
        for (var date = nowParis.Date; ; date = date.AddDays(1))
        {
            if (!slotWeekdays.Contains(date.DayOfWeek) || date.AddHours(20) <= nowParis)
            {
                continue;
            }

            if (found == index)
            {
                return date;
            }

            found++;
        }
    }

    private static async Task<IPage> LoginAndNavigateToTrainingsAsync(TrainingScreenFixture fixture, string email)
    {
        var page = await fixture.LoginAsync(email);
        await page.Locator(".tab-bar a:has-text('Entraînement')").ClickAsync();
        await page.WaitForURLAsync("**/entrainements");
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
    /// Attend le retour à l'état "sans réponse" avant de rendre la main : ClickAsync ne garantit
    /// que le dispatch DOM, pas la fin du DELETE + ReloadAsync en arrière-plan — sinon le contexte
    /// se ferme avant l'annulation et laisse une Réponse fantôme pour le prochain run.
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
    /// Assertion unique (TESTING_GUIDELINES.md) pour une carte répondue :
    /// libellé de Réponse et roster présent/absent/sans réponse, vérifiés ensemble.
    /// </summary>
    private static async Task AssertCardStateAsync(
        IPage page, int cardIndex, string expectedResponse, int present, int absent, int unknown)
    {
        var card = GetCard(page, cardIndex);
        await Assertions.Expect(card.Locator(".responded-row")).ToContainTextAsync($"Répondu :\n{expectedResponse}");

        var summary = card.Locator(".summary-line");
        await Assertions.Expect(summary).ToContainTextAsync($"{present} présent");
        await Assertions.Expect(summary).ToContainTextAsync($"{absent} absent");
        await Assertions.Expect(summary).ToContainTextAsync($"{unknown} sans réponse");
    }

    /// <summary>Assertion unique pour une carte sans réponse : boutons visibles et roster.</summary>
    private static async Task AssertUnansweredAsync(IPage page, int cardIndex, int present, int absent, int unknown)
    {
        var card = GetCard(page, cardIndex);
        await Assertions.Expect(card.Locator("button.btn-present")).ToBeVisibleAsync();

        var summary = card.Locator(".summary-line");
        await Assertions.Expect(summary).ToContainTextAsync($"{present} présent");
        await Assertions.Expect(summary).ToContainTextAsync($"{absent} absent");
        await Assertions.Expect(summary).ToContainTextAsync($"{unknown} sans réponse");
    }

    /// <summary>
    /// Assertion unique pour une carte annulée (Entraîneur/Admin) : grisée, repliée (pas de
    /// chevron), sans boutons Présent/Absent ni résumé des Réponses, bouton Rétablir visible.
    /// </summary>
    private static async Task AssertCancelledCardAsync(IPage page, int cardIndex)
    {
        var card = GetCard(page, cardIndex);
        await Assertions.Expect(card).ToHaveClassAsync(new Regex("muted"));
        await Assertions.Expect(card.Locator(".cancelled-badge")).ToBeVisibleAsync();
        await Assertions.Expect(card.Locator("button.chevron")).Not.ToBeVisibleAsync();
        await Assertions.Expect(card.Locator("button.btn-present")).Not.ToBeVisibleAsync();
        await Assertions.Expect(card.Locator("button.btn-absent")).Not.ToBeVisibleAsync();
        await Assertions.Expect(card.Locator("button.restore")).ToBeVisibleAsync();
        await Assertions.Expect(card.Locator(".summary-line")).Not.ToBeVisibleAsync();
    }

    /// <summary>Assertion unique pour une carte rétablie : plus grisée, chevron de retour, plus de bouton Rétablir.</summary>
    private static async Task AssertRestoredCardAsync(IPage page, int cardIndex)
    {
        var card = GetCard(page, cardIndex);
        await Assertions.Expect(card).Not.ToHaveClassAsync(new Regex("muted"));
        await Assertions.Expect(card.Locator(".cancelled-badge")).Not.ToBeVisibleAsync();
        await Assertions.Expect(card.Locator("button.chevron")).ToBeVisibleAsync();
        await Assertions.Expect(card.Locator("button.restore")).Not.ToBeVisibleAsync();
    }
}

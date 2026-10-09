using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static HandballAsb.Web.PlaywrightTests.UiSteps;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// Écran Entraînement (issue #20), contre le Supabase local —
/// comptes fixtures `joueur01.local@yopmail.com` et `entraineur.local@yopmail.com`, issus de supabase/seed.sql.
/// Backend réel et partagé, sans reset entre les runs : chaque parcours cible des cartes
/// d'indices différents pour rester indépendant des autres, et se remet dans l'état
/// "sans réponse" avant de commencer (`EnsureUnansweredAsync`).
/// </summary>
[Collection(BackendFixtureCollection.Name)]
public sealed class TrainingScreenTests(TrainingScreenFixture fixture)
{
    private const string PlayerEmail = "joueur01.local@yopmail.com";
    private const string CoachEmail = "entraineur.local@yopmail.com";

    [Fact]
    public async Task JoueurRepond_PersisteApresRechargement_PuisChangeEtAnnuleSaReponse()
    {
        // Arrange
        var page = await OpenTabAsync(await fixture.LoginAsync(PlayerEmail), "Entraînement", "entrainements");
        try
        {
            var card = await EnsureUnansweredAsync(page, cardIndex: 0);

            // Act
            await card.Locator("button.btn-present").ClickAsync();

            // Assert
            await AssertRespondedAsync(page, cardIndex: 0, expectedResponse: "Présent", present: 1, absent: 0);

            // Act : rechargement complet — régression du bug PostgrestDateTimeExtensions
            // (starts_at renvoyé en heure locale, cassant la fusion avec l'occurrence virtuelle).
            await page.ReloadAsync();
            await page.WaitForSelectorAsync(".card-list");

            // Assert
            await AssertRespondedAsync(page, cardIndex: 0, expectedResponse: "Présent", present: 1, absent: 0);

            // Act : change d'avis via le crayon.
            card = GetCard(page, 0);
            await card.Locator("button[title=\"Modifier ma réponse\"]").ClickAsync();
            await card.Locator("button.btn-absent").ClickAsync();

            // Assert
            await AssertRespondedAsync(page, cardIndex: 0, expectedResponse: "Absent", present: 0, absent: 1);

            // Act
            await GetCard(page, 0).Locator("button[title=\"Annuler ma réponse\"]").ClickAsync();

            // Assert
            await AssertUnansweredAsync(page, cardIndex: 0);
        }
        finally
        {
            await CancelResponseIfAnyAsync(page, cardIndex: 0);
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task EntraineurAnnuleParLaPageEtParLeMenu_PuisRetablit()
    {
        // Arrange : deux cas d'annulation sur deux occurrences distinctes.
        // - indice 5, encore virtuelle, annulée par la page dédiée : elle ne doit plus purement et
        //   simplement disparaître de la liste (régression réelle), mais se matérialiser
        //   cancelled=true pour rester visible, grisée et rétablissable ;
        // - indice 3, matérialisée par une Réponse du Joueur, annulée par le menu de la carte (issue #71).
        var playerPage = await fixture.LoginAsync(PlayerEmail);
        var page = await OpenTabAsync(await fixture.LoginAsync(CoachEmail), "Entraînement", "entrainements");
        var pageCancelDate = NthUpcomingSlotDate(index: 5);
        var menuCancelDate = NthUpcomingSlotDate(index: 3);
        var cancellationIds = new List<Guid>();
        try
        {
            await OpenTabAsync(playerPage, "Entraînement", "entrainements");
            var playerCard = await EnsureUnansweredAsync(playerPage, cardIndex: 3);
            await playerCard.Locator("button.btn-present").ClickAsync();
            await AssertRespondedAsync(playerPage, cardIndex: 3, expectedResponse: "Présent", present: 1, absent: 0);

            await page.ReloadAsync();
            await page.WaitForSelectorAsync(".card-list");

            // `.card-list` peut apparaître transitoirement avant le chargement réel : on attend une
            // vraie carte avant de fixer le compte de référence.
            await Assertions.Expect(page.Locator(".card").First).ToBeVisibleAsync();
            var countBefore = await page.Locator(".card").CountAsync();

            // Act : annulation par la page dédiée (menu ⚙).
            await OpenSettingsEntryAsync(page, "Annuler des Entraînements");
            await page.WaitForURLAsync("**/annulation-entrainement");
            await page.Locator(".cancellation-form .start-date").FillAsync(pageCancelDate.ToString("yyyy-MM-dd"));
            await page.Locator(".cancellation-form .end-date").FillAsync(pageCancelDate.ToString("yyyy-MM-dd"));
            await page.Locator(".cancellation-form > button").ClickAsync();

            // Assert : la carte reste présente (comptage inchangé), mais grisée et rétablissable.
            await Assertions.Expect(page.Locator(".card")).ToHaveCountAsync(countBefore);
            await AssertCancelledCardAsync(page, cardIndex: 5);
            cancellationIds.Add(await fixture.FindTrainingCancellationIdAsync(page, pageCancelDate, pageCancelDate));

            // Act : rétablissement — seul vrai chemin de retour arrière, la ligne
            // training_cancellation elle-même n'est jamais revérifiée pour un Entraînement
            // déjà matérialisé (voir RestoreTrainingAsync).
            await GetCard(page, 5).Locator("button.restore").ClickAsync();

            // Assert
            await AssertRestoredCardAsync(page, cardIndex: 5);

            // Act : annulation par le menu secondaire de la carte.
            var card = GetCard(page, 3);
            await card.Locator("button.menu-trigger").ClickAsync();
            await card.Locator("button.menu-item:has-text('Annuler cet Entraînement')").ClickAsync();

            // Assert
            await AssertCancelledCardAsync(page, cardIndex: 3);
            cancellationIds.Add(await fixture.FindTrainingCancellationIdAsync(page, menuCancelDate, menuCancelDate));

            // Act
            await GetCard(page, 3).Locator("button.restore").ClickAsync();

            // Assert
            await AssertRestoredCardAsync(page, cardIndex: 3);
        }
        finally
        {
            // Nettoyage : chaque annulation crée une ligne training_cancellation, jamais supprimée par
            // le rétablissement (il ne touche que training.cancelled, spec §4 — voir RestoreTrainingAsync).
            foreach (var id in cancellationIds)
            {
                await fixture.DeleteTrainingCancellationAsync(page, id);
            }

            await CancelResponseIfAnyAsync(playerPage, cardIndex: 3);
            await playerPage.Context.CloseAsync();
            await page.Context.CloseAsync();
        }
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

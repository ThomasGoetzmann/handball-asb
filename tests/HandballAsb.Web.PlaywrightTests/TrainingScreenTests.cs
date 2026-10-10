using Microsoft.Playwright;
using static HandballAsb.Web.PlaywrightTests.UiSteps;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// Écran Entraînement (issue #20), contre le Supabase local —
/// comptes fixtures `joueur01.local@yopmail.com` et `entraineur.local@yopmail.com`, issus de supabase/seed.sql.
/// Backend réel et partagé, sans reset entre les runs : chaque parcours part de cartes
/// d'indices différents, figées ensuite par leur date (`PinByDateAsync`),
/// et se remet dans l'état "sans réponse" avant de commencer (`EnsureUnansweredAsync`).
/// L'affichage détaillé d'une carte annulée est testé en bUnit (TrainingCardTests).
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
        var card = await PinByDateAsync(page, page.Locator(".card").Nth(0));
        try
        {
            await EnsureUnansweredAsync(card);

            // Act
            await card.Locator("button.btn-present").ClickAsync();

            // Assert
            await AssertRespondedAsync(card, expectedResponse: "Présent", present: 1, absent: 0);

            // Act : rechargement complet — régression du bug PostgrestDateTimeExtensions
            // (starts_at renvoyé en heure locale, cassant la fusion avec l'occurrence virtuelle).
            await page.ReloadAsync();
            await page.WaitForSelectorAsync(".card-list");

            // Assert
            await AssertRespondedAsync(card, expectedResponse: "Présent", present: 1, absent: 0);

            // Act : change d'avis via le crayon.
            await card.Locator("button[title=\"Modifier ma réponse\"]").ClickAsync();
            await card.Locator("button.btn-absent").ClickAsync();

            // Assert
            await AssertRespondedAsync(card, expectedResponse: "Absent", present: 0, absent: 1);

            // Act
            await card.Locator("button[title=\"Annuler ma réponse\"]").ClickAsync();

            // Assert
            await AssertUnansweredAsync(card);
        }
        finally
        {
            await CancelResponseIfAnyAsync(card);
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
        var page = await OpenTabAsync(await fixture.LoginAsync(CoachEmail), "Entraînement", "entrainements");
        var virtualCard = await PinByDateAsync(page, page.Locator(".card").Nth(5));
        var materializedCard = await PinByDateAsync(page, page.Locator(".card").Nth(3));
        var virtualDate = ParseDate(await virtualCard.GetAttributeAsync("data-date"));
        var materializedDate = ParseDate(await materializedCard.GetAttributeAsync("data-date"));

        var playerPage = await OpenTabAsync(await fixture.LoginAsync(PlayerEmail), "Entraînement", "entrainements");
        var playerCard = playerPage.Locator($".card[data-date='{materializedDate:yyyy-MM-dd}']");
        var cancellationIds = new List<Guid>();
        try
        {
            await EnsureUnansweredAsync(playerCard);
            await playerCard.Locator("button.btn-present").ClickAsync();
            await AssertRespondedAsync(playerCard, expectedResponse: "Présent", present: 1, absent: 0);

            await page.ReloadAsync();
            await page.WaitForSelectorAsync(".card-list");

            // Act : annulation par la page dédiée (menu ⚙).
            await OpenSettingsEntryAsync(page, "Annuler des Entraînements");
            await page.WaitForURLAsync("**/annulation-entrainement");
            await page.Locator(".cancellation-form .start-date").FillAsync(virtualDate.ToString("yyyy-MM-dd"));
            await page.Locator(".cancellation-form .end-date").FillAsync(virtualDate.ToString("yyyy-MM-dd"));
            await page.Locator(".cancellation-form > button").ClickAsync();

            // Assert : la carte reste présente, mais annulée.
            await AssertCancelledAsync(virtualCard, cancelled: true);
            cancellationIds.Add(await fixture.FindTrainingCancellationIdAsync(page, virtualDate, virtualDate));

            // Act : rétablissement — seul vrai chemin de retour arrière, la ligne
            // training_cancellation elle-même n'est jamais revérifiée pour un Entraînement
            // déjà matérialisé (voir RestoreTrainingAsync).
            await virtualCard.Locator("button.restore").ClickAsync();

            // Assert
            await AssertCancelledAsync(virtualCard, cancelled: false);

            // Act : annulation par le menu secondaire de la carte.
            await materializedCard.Locator("button.menu-trigger").ClickAsync();
            await materializedCard.Locator("button.menu-item:has-text('Annuler cet Entraînement')").ClickAsync();

            // Assert
            await AssertCancelledAsync(materializedCard, cancelled: true);
            cancellationIds.Add(await fixture.FindTrainingCancellationIdAsync(page, materializedDate, materializedDate));

            // Act
            await materializedCard.Locator("button.restore").ClickAsync();

            // Assert
            await AssertCancelledAsync(materializedCard, cancelled: false);
        }
        finally
        {
            // Nettoyage : chaque annulation crée une ligne training_cancellation, jamais supprimée par
            // le rétablissement (il ne touche que training.cancelled, issue #11 — voir RestoreTrainingAsync).
            foreach (var id in cancellationIds)
            {
                await fixture.DeleteTrainingCancellationAsync(page, id);
            }

            await CancelResponseIfAnyAsync(playerCard);
            await playerPage.Context.CloseAsync();
            await page.Context.CloseAsync();
        }
    }

    private static DateTime ParseDate(string? date) =>
        DateTime.ParseExact(date!, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// Assertion unique : badge Annulé et bouton Rétablir présents ou absents ensemble.
    /// Le reste de l'affichage d'une carte annulée est vérifié en bUnit.
    /// </summary>
    private static async Task AssertCancelledAsync(ILocator card, bool cancelled)
    {
        if (cancelled)
        {
            await Assertions.Expect(card.Locator(".cancelled-badge")).ToBeVisibleAsync();
            await Assertions.Expect(card.Locator("button.restore")).ToBeVisibleAsync();
        }
        else
        {
            await Assertions.Expect(card.Locator(".cancelled-badge")).Not.ToBeVisibleAsync();
            await Assertions.Expect(card.Locator("button.restore")).Not.ToBeVisibleAsync();
        }
    }
}

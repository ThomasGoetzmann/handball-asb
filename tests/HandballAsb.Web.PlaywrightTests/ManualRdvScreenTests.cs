using System.Globalization;
using Microsoft.Playwright;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// Rdv manuels (issue #27), contre le Supabase local — compte fixture
/// `entraineur.local@yopmail.com`, issus de supabase/seed.sql. Couvre le cycle complet création → affichage →
/// suppression via la modale inline (remplace la page dédiée d'origine, retour utilisateur), et
/// les deux régressions signalées en usage réel : un Rdv manuel qui ne correspondait à aucun
/// Créneau récurrent n'apparaissait jamais dans la liste (voir TrainingService.ComputeOccurrences),
/// et la sélection Domicile/Extérieur ne "prenait" pas dans le formulaire de Match.
/// </summary>
[Collection(BackendFixtureCollection.Name)]
public sealed class ManualRdvScreenTests(TrainingScreenFixture fixture)
{
    private const string CoachEmail = "entraineur.local@yopmail.com";

    [Fact]
    public async Task CreateManualTraining_UnalignedWithSlot_AppearsInList_ThenDeleteRemovesIt()
    {
        // Arrange : jour choisi hors du Créneau récurrent seedé (mardi/jeudi, issue #18) — c'est
        // précisément le cas qui ne s'affichait jamais avant le correctif de ComputeOccurrences.
        var page = await fixture.LoginAsync(CoachEmail);
        var targetDate = NextDateExcludingSlotWeekdays();
        var dateLabel = FormatFrenchDate(targetDate);
        try
        {
            await page.Locator(".tab-bar a:has-text('Entraînement')").ClickAsync();
            await page.WaitForURLAsync("**/entrainements");
            await page.WaitForSelectorAsync(".card-list, .empty");

            // Act : ouverture de la modale depuis le bouton inline en haut de liste (remplace
            // l'ancienne entrée du menu ⚙ + page dédiée).
            await page.Locator(".list-actions > button").ClickAsync();
            await Assertions.Expect(page.Locator(".modal-panel")).ToBeVisibleAsync();

            await page.Locator(".modal-panel input.date").FillAsync(targetDate.ToString("yyyy-MM-dd"));
            await page.Locator(".modal-panel input.start-time").FillAsync("18:00");

            // Assert : l'heure de fin se cale automatiquement sur +2h.
            Assert.Equal("20:00", await page.Locator(".modal-panel input.end-time").InputValueAsync());

            await page.Locator(".modal-panel button.submit").ClickAsync();

            // Assert : la modale se ferme et la carte apparaît, sans rechargement de page (la liste
            // se met à jour en place — régression réelle sur la création avant ce correctif).
            await Assertions.Expect(page.Locator(".modal-backdrop")).Not.ToBeVisibleAsync();
            var card = page.Locator(".card").Filter(new LocatorFilterOptions { HasTextString = dateLabel });
            await Assertions.Expect(card).ToBeVisibleAsync();
            await Assertions.Expect(card.Locator(".when-time")).ToContainTextAsync("18h00 – 20h00");

            // Act : suppression réelle via le menu secondaire (réservée aux Rdv manuels, #27).
            await card.Locator("button.menu-trigger").ClickAsync();
            await card.Locator("button.menu-item.danger:not(.icon-x)").ClickAsync();
            await card.Locator(".menu-confirm-actions button", new LocatorLocatorOptions { HasTextString = "Confirmer" }).ClickAsync();

            // Assert : la carte a bien disparu (suppression physique, pas juste grisée).
            await Assertions.Expect(page.Locator(".card").Filter(new LocatorFilterOptions { HasTextString = dateLabel })).Not.ToBeVisibleAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task CreateManualMatch_AwaySelection_ShowsExterieur_ThenDeleteRemovesIt()
    {
        // Arrange
        var page = await fixture.LoginAsync(CoachEmail);
        const string opponent = "Test E2E Adversaire";
        try
        {
            await page.Locator(".tab-bar a:has-text('Match')").ClickAsync();
            await page.WaitForURLAsync("**/matchs");
            await page.WaitForSelectorAsync(".card-list, .empty");

            // Act
            await page.Locator(".list-actions > button").ClickAsync();
            await Assertions.Expect(page.Locator(".modal-panel")).ToBeVisibleAsync();

            await page.Locator(".modal-panel input.opponent").FillAsync(opponent);
            // Régression réelle : la sélection Domicile/Extérieur ne "prenait" pas (select lié à
            // un bool). Le correctif lie le select à une string ; ce test échouerait sinon.
            await page.Locator(".modal-panel select.is-home").SelectOptionAsync("false");
            await page.Locator(".modal-panel input.undated").CheckAsync();

            await page.Locator(".modal-panel button.submit").ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator(".modal-backdrop")).Not.ToBeVisibleAsync();
            var card = page.Locator(".card").Filter(new LocatorFilterOptions { HasTextString = opponent });
            await Assertions.Expect(card).ToBeVisibleAsync();
            await Assertions.Expect(card.Locator(".venue")).ToContainTextAsync("Extérieur");

            // Act : suppression réelle.
            await card.Locator("button.menu-trigger").ClickAsync();
            await card.Locator("button.menu-item.danger:not(.icon-x)").ClickAsync();
            await card.Locator(".menu-confirm-actions button", new LocatorLocatorOptions { HasTextString = "Confirmer" }).ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator(".card").Filter(new LocatorFilterOptions { HasTextString = opponent })).Not.ToBeVisibleAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    /// <summary>
    /// Prochain jour (à partir de demain) qui n'est ni mardi ni jeudi — jours du Créneau récurrent
    /// seedé (issue #18) — dupliqué ici volontairement, comme <c>TrainingScreenTests.NthUpcomingSlotDate</c> :
    /// ce test ne peut pas appeler du code interne de HandballAsb.Web.
    /// </summary>
    private static DateTime NextDateExcludingSlotWeekdays()
    {
        var parisTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");
        var nowParis = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, parisTimeZone);
        var date = nowParis.Date.AddDays(1);
        while (date.DayOfWeek is DayOfWeek.Tuesday or DayOfWeek.Thursday)
        {
            date = date.AddDays(1);
        }

        return date;
    }

    // Même formatage que TrainingCard.FormatDate — dupliqué ici volontairement, voir la note ci-dessus.
    private static string FormatFrenchDate(DateTime date)
    {
        var culture = CultureInfo.GetCultureInfo("fr-FR");
        var dayName = culture.TextInfo.ToTitleCase(date.ToString("dddd", culture));
        var monthName = culture.TextInfo.ToTitleCase(date.ToString("MMMM", culture));
        return $"{dayName} {date.Day} {monthName}";
    }
}

using System.Globalization;
using Microsoft.Playwright;
using static HandballAsb.Web.PlaywrightTests.UiSteps;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// Rdv manuels (issue #27), contre le Supabase local — compte fixture
/// `entraineur.local@yopmail.com`, issu de supabase/seed.sql. Couvre le cycle complet création → affichage →
/// suppression via la modale inline (remplace la page dédiée d'origine, retour utilisateur), et
/// les deux régressions signalées en usage réel : un Rdv manuel qui ne correspondait à aucun
/// Créneau récurrent n'apparaissait jamais dans la liste (voir TrainingService.ComputeOccurrences),
/// et la sélection Domicile/Extérieur ne "prenait" pas dans le formulaire de Match.
/// </summary>
[Collection(BackendFixtureCollection.Name)]
public sealed class ManualRdvScreenTests(TrainingScreenFixture fixture)
{
    private const string CoachEmail = "entraineur.local@yopmail.com";
    private const string Opponent = "Test E2E Adversaire";

    [Fact]
    public async Task EntraineurCreePuisSupprimeUnEntrainementEtUnMatchManuels()
    {
        // Arrange : jour choisi hors du Créneau récurrent seedé (mardi/jeudi, issue #18) — c'est
        // précisément le cas qui ne s'affichait jamais avant le correctif de ComputeOccurrences.
        var page = await OpenTabAsync(await fixture.LoginAsync(CoachEmail), "Entraînement", "entrainements");
        var targetDate = NextDateExcludingSlotWeekdays();
        var trainingCard = page.Locator(".card").Filter(new LocatorFilterOptions { HasTextString = FormatFrenchDate(targetDate) });
        var matchCard = page.Locator(".card").Filter(new LocatorFilterOptions { HasTextString = Opponent });
        try
        {
            // Act : ouverture de la modale depuis le bouton inline en haut de liste.
            await page.Locator(".list-actions > button").ClickAsync();
            await page.Locator(".modal-panel input.date").FillAsync(targetDate.ToString("yyyy-MM-dd"));
            await page.Locator(".modal-panel input.start-time").FillAsync("18:00");

            // Assert : l'heure de fin se cale automatiquement sur +2h.
            Assert.Equal("20:00", await page.Locator(".modal-panel input.end-time").InputValueAsync());

            // Act
            await page.Locator(".modal-panel button.submit").ClickAsync();

            // Assert : la modale se ferme et la carte apparaît, sans rechargement de page (la liste
            // se met à jour en place — régression réelle sur la création avant ce correctif).
            await Assertions.Expect(page.Locator(".modal-backdrop")).Not.ToBeVisibleAsync();
            await Assertions.Expect(trainingCard.Locator(".when-time")).ToContainTextAsync("18h00 – 20h00");

            // Act : suppression réelle via le menu secondaire (réservée aux Rdv manuels, #27).
            await DeleteManualRdvAsync(trainingCard);

            // Assert : la carte a bien disparu (suppression physique, pas juste grisée).
            await Assertions.Expect(trainingCard).Not.ToBeVisibleAsync();

            // Act : Match manuel, à l'extérieur et non daté.
            await OpenTabAsync(page, "Match", "matchs");
            await page.Locator(".list-actions > button").ClickAsync();
            await page.Locator(".modal-panel input.opponent").FillAsync(Opponent);
            // Régression réelle : la sélection Domicile/Extérieur ne "prenait" pas (select lié à
            // un bool). Le correctif lie le select à une string ; ce test échouerait sinon.
            await page.Locator(".modal-panel select.is-home").SelectOptionAsync("false");
            await page.Locator(".modal-panel input.undated").CheckAsync();
            await page.Locator(".modal-panel button.submit").ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator(".modal-backdrop")).Not.ToBeVisibleAsync();
            await Assertions.Expect(matchCard.Locator(".venue")).ToContainTextAsync("Extérieur");

            // Act
            await DeleteManualRdvAsync(matchCard);

            // Assert
            await Assertions.Expect(matchCard).Not.ToBeVisibleAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    private static async Task DeleteManualRdvAsync(ILocator card)
    {
        await card.Locator("button.menu-trigger").ClickAsync();
        await card.Locator("button.menu-item.danger:not(.icon-x)").ClickAsync();
        await card.Locator(".menu-confirm-actions button", new LocatorLocatorOptions { HasTextString = "Confirmer" }).ClickAsync();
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

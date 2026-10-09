using Microsoft.Playwright;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// Sélecteur de Compétition de l'écran Match (issue #160, généralise l'ex-filtre codé en dur
/// Tous/SM1/SM2) — compte fixture `entraineur.local@yopmail.com` (Entraîneur, Équipe SM), qui n'a qu'une
/// seule Équipe mais déjà trois Compétitions (SM1/SM2 depuis `seed_sm`, "CdM Enc." ajoutée par
/// `seed_teams_competitions`, issue #156) : cas mono-Équipe/multi-Compétition, distinct du cas
/// multi-Équipe couvert par <see cref="MatchScreenMultiTeamTests"/>. Lecture seule (aucune Réponse
/// écrite), donc pas de nettoyage en <c>finally</c> contrairement à <see cref="MatchScreenTests"/>.
/// Données seedées par `seed_matches` : 2 Matchs SM1 (tous deux datés), 2 Matchs SM2 (dont 1 non
/// daté), aucun Match "CdM Enc." — 4 au total avec le filtre "Tous". Les 2 Matchs de
/// supabase/seed.sql (~30 jours plus tard) restent hors de l'horizon par défaut (un mois).
/// </summary>
[Collection(BackendFixtureCollection.Name)]
public sealed class MatchScreenCompetitionFilterTests(TrainingScreenFixture fixture)
{
    private const string CoachEmail = "entraineur.local@yopmail.com";

    [Fact]
    public async Task ChipsTousSm1Sm2_FiltrentLaListeParCompetition()
    {
        // Arrange
        var page = await LoginAndNavigateToMatchesAsync(fixture, CoachEmail);
        try
        {
            // Assert : chips "Tous" + une par Compétition visible (SM1, SM2, CdM Enc.), "Tous" actif
            // par défaut, 4 Matchs affichés (issue #160, aucun changement pour un Utilisateur
            // mono-Équipe tant que "Tous" reste sélectionné).
            var chips = page.Locator(".competition-selector button");
            await Assertions.Expect(chips).ToHaveCountAsync(4);
            await Assertions.Expect(page.Locator(".competition-selector button", new PageLocatorOptions { HasTextString = "Tous" })).ToHaveClassAsync("active");
            await Assertions.Expect(page.Locator(".card")).ToHaveCountAsync(4);

            // Act : filtre sur SM1.
            await page.Locator(".competition-selector button", new PageLocatorOptions { HasTextString = "SM1" }).ClickAsync();

            // Assert : seuls les 2 Matchs SM1 restent, chacun avec la bonne pastille.
            await Assertions.Expect(page.Locator(".card")).ToHaveCountAsync(2);
            await Assertions.Expect(page.Locator(".competition-pill")).ToHaveTextAsync(["SM1", "SM1"]);

            // Act : filtre sur SM2.
            await page.Locator(".competition-selector button", new PageLocatorOptions { HasTextString = "SM2" }).ClickAsync();

            // Assert : seuls les 2 Matchs SM2 restent (dont le Match non daté, issue #158).
            await Assertions.Expect(page.Locator(".card")).ToHaveCountAsync(2);
            await Assertions.Expect(page.Locator(".competition-pill")).ToHaveTextAsync(["SM2", "SM2"]);

            // Act : retour à "Tous".
            await page.Locator(".competition-selector button", new PageLocatorOptions { HasTextString = "Tous" }).ClickAsync();

            // Assert : les 4 Matchs reviennent.
            await Assertions.Expect(page.Locator(".card")).ToHaveCountAsync(4);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Fact]
    public async Task BoutonCreer_RestVisible_QuelQueSoitLeFiltreCompetition()
    {
        // Arrange — une seule Équipe coachable (SM) : le bouton "+ Créer un Match" (issue #160,
        // même emplacement empilé sous le filtre que "+ Créer un Entraînement", #159) ne doit
        // jamais dépendre du filtre Compétition tant qu'une seule Équipe est possible.
        var page = await LoginAndNavigateToMatchesAsync(fixture, CoachEmail);
        try
        {
            // Assert
            await Assertions.Expect(page.Locator(".list-actions button", new PageLocatorOptions { HasTextString = "Créer" })).ToBeVisibleAsync();

            // Act
            await page.Locator(".competition-selector button", new PageLocatorOptions { HasTextString = "SM2" }).ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator(".list-actions button", new PageLocatorOptions { HasTextString = "Créer" })).ToBeVisibleAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    private static async Task<IPage> LoginAndNavigateToMatchesAsync(TrainingScreenFixture fixture, string email)
    {
        var page = await fixture.LoginAsync(email);
        await page.Locator(".tab-bar a:has-text('Match')").ClickAsync();
        await page.WaitForURLAsync("**/matchs");
        await page.WaitForSelectorAsync(".card-list, .empty");
        return page;
    }
}

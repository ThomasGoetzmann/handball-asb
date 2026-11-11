using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static HandballAsb.Web.PlaywrightTests.UiSteps;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// Écran Match (issue #22), contre le Supabase local — comptes fixtures
/// `joueur01.local@yopmail.com` et `entraineur.local@yopmail.com` (Équipe SM), issus de supabase/seed.sql.
/// Les Matchs de `seed_matches` sont datés relativement au jour du `supabase db reset` (SM1 et SM2, dont un SM2 non daté) :
/// les tests ne comptent donc pas les cartes, mais il faut refaire un reset une fois passés les Matchs seedés sans Réponse
/// (une à deux semaines après le reset) : le parcours Joueur le signale explicitement.
/// Backend réel et partagé, sans reset entre les runs — même précaution que
/// <see cref="TrainingScreenTests"/> : un parcours qui écrit une Réponse revient à l'état
/// "sans réponse" avant de commencer et en `finally`.
/// La pastille de Compétition et le lien Maps d'une carte sont testés en bUnit (MatchCardTests).
/// </summary>
[Collection(BackendFixtureCollection.Name)]
public sealed class MatchScreenTests(TrainingScreenFixture fixture)
{
    private const string PlayerEmail = "joueur01.local@yopmail.com";
    private const string CoachEmail = "entraineur.local@yopmail.com";

    [Fact]
    public async Task JoueurRepond_PersisteApresRechargement_PuisChangeEtAnnuleSaReponse()
    {
        // Arrange
        var page = await OpenTabAsync(await fixture.LoginAsync(PlayerEmail), "Match", "matchs");
        var card = await PinByDateAsync(page, await FirstMatchWithoutResponseAsync(page));
        try
        {
            await EnsureUnansweredAsync(card);

            // Act
            await card.Locator("button.btn-present").ClickAsync();

            // Assert
            await AssertRespondedAsync(card, expectedResponse: "Présent", present: 1, absent: 0);

            // Act
            await page.ReloadAsync();
            await OpenTabAsync(page, "Match", "matchs");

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
    public async Task EntraineurMonoEquipe_FiltreParCompetition_EtGardeLeBoutonCreer()
    {
        // Arrange : une seule Équipe (SM) mais déjà trois Compétitions (SM1/SM2 depuis `seed_sm`,
        // "CdM Enc." ajoutée par `seed_teams_competitions`, issue #156) — cas mono-Équipe/
        // multi-Compétition, distinct du cas multi-Équipe de <see cref="MultiTeamCoachTests"/>.
        var page = await OpenTabAsync(await fixture.LoginAsync(CoachEmail), "Match", "matchs");
        try
        {
            // Assert : chips "Tous" + une par Compétition, "Tous" actif par défaut (issue #160).
            await Assertions.Expect(page.Locator(".competition-selector button")).ToHaveCountAsync(4);
            await Assertions.Expect(Chip(page, ".competition-selector", "Tous")).ToHaveClassAsync("active");
            await AssertMatchListAsync(page, "SM1", "SM2");

            // Act
            await Chip(page, ".competition-selector", "SM1").ClickAsync();

            // Assert
            await AssertMatchListAsync(page, "SM1");

            // Act
            await Chip(page, ".competition-selector", "SM2").ClickAsync();

            // Assert : dont le Match non daté (issue #158).
            await AssertMatchListAsync(page, "SM2");

            // Act
            await Chip(page, ".competition-selector", "Tous").ClickAsync();

            // Assert
            await AssertMatchListAsync(page, "SM1", "SM2");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    /// <summary>
    /// Assertion unique pour la liste filtrée : au moins un Match de chaque Compétition attendue, aucun d'une autre,
    /// et bouton "+ Créer un Match" toujours visible — une seule Équipe coachable, il ne dépend jamais du filtre (issue #160).
    /// </summary>
    private static async Task AssertMatchListAsync(IPage page, params string[] expectedCompetitions)
    {
        var pills = page.Locator(".competition-pill");
        foreach (var competition in expectedCompetitions)
        {
            await Assertions.Expect(pills.Filter(new LocatorFilterOptions { HasTextRegex = ExactText(competition) }).First).ToBeVisibleAsync();
        }

        var otherPills = expectedCompetitions.Aggregate(pills, (remaining, competition) =>
            remaining.Filter(new LocatorFilterOptions { HasNotTextRegex = ExactText(competition) }));
        await Assertions.Expect(otherPills).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator(".list-actions button", new PageLocatorOptions { HasTextString = "Créer" })).ToBeVisibleAsync();
    }

    private static Regex ExactText(string text) => new($"^{Regex.Escape(text)}$");

    // Les Matchs "double Sélection" du seed ont déjà des Réponses : prendre le premier venu
    // ferait compter celles des autres Joueurs une fois les Matchs sans Réponse passés.
    private static async Task<ILocator> FirstMatchWithoutResponseAsync(IPage page)
    {
        var datedCards = page.Locator(".card[data-date]:not(.muted)");
        await Assertions.Expect(datedCards.Locator(".summary-line").First).ToBeVisibleAsync();

        var withoutResponse = datedCards.Filter(new LocatorFilterOptions
        {
            Has = page.Locator(".summary-line", new PageLocatorOptions { HasTextRegex = new Regex(@"^\s*0 présent\b") }),
        });
        if (await withoutResponse.CountAsync() == 0)
        {
            throw new InvalidOperationException("Aucun Match daté sans Réponse : les Matchs du seed sont passés, relancer `supabase db reset`.");
        }

        return withoutResponse.First;
    }
}

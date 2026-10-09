using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static HandballAsb.Web.PlaywrightTests.UiSteps;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// Écran Match (issue #22), contre le Supabase local — comptes fixtures
/// `joueur01.local@yopmail.com` et `entraineur.local@yopmail.com` (Équipe SM), issus de supabase/seed.sql.
/// Données seedées par `seed_matches` : 2 Matchs SM1 (tous deux datés), 2 Matchs SM2 (dont 1 non
/// daté), aucun Match "CdM Enc." — 4 au total avec le filtre "Tous". Les 2 Matchs de
/// supabase/seed.sql (~30 jours plus tard) restent hors de l'horizon par défaut (un mois).
/// Backend réel et partagé, sans reset entre les runs — même précaution que
/// <see cref="TrainingScreenTests"/> : un parcours qui écrit une Réponse revient à l'état
/// "sans réponse" avant de commencer et en `finally`.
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
        try
        {
            var card = await EnsureUnansweredAsync(page, cardIndex: 0);

            // Act
            await card.Locator("button.btn-present").ClickAsync();

            // Assert
            await AssertDatedCardAsync(page, cardIndex: 0, expectedResponse: "Présent", present: 1, absent: 0);

            // Act
            await page.ReloadAsync();
            await OpenTabAsync(page, "Match", "matchs");

            // Assert
            await AssertDatedCardAsync(page, cardIndex: 0, expectedResponse: "Présent", present: 1, absent: 0);

            // Act : change d'avis via le crayon.
            card = GetCard(page, 0);
            await card.Locator("button[title=\"Modifier ma réponse\"]").ClickAsync();
            await card.Locator("button.btn-absent").ClickAsync();

            // Assert
            await AssertDatedCardAsync(page, cardIndex: 0, expectedResponse: "Absent", present: 0, absent: 1);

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
    public async Task EntraineurMonoEquipe_FiltreParCompetition_EtGardeLeBoutonCreer()
    {
        // Arrange : une seule Équipe (SM) mais déjà trois Compétitions (SM1/SM2 depuis `seed_sm`,
        // "CdM Enc." ajoutée par `seed_teams_competitions`, issue #156) — cas mono-Équipe/
        // multi-Compétition, distinct du cas multi-Équipe de <see cref="MultiTeamCoachTests"/>.
        var page = await OpenTabAsync(await fixture.LoginAsync(CoachEmail), "Match", "matchs");
        try
        {
            // Assert : chips "Tous" + une par Compétition, "Tous" actif par défaut, 4 Matchs (issue #160).
            await Assertions.Expect(page.Locator(".competition-selector button")).ToHaveCountAsync(4);
            await Assertions.Expect(CompetitionChip(page, "Tous")).ToHaveClassAsync("active");
            await AssertMatchListAsync(page, count: 4);

            // Act
            await CompetitionChip(page, "SM1").ClickAsync();

            // Assert
            await AssertMatchListAsync(page, count: 2, onlyCompetition: "SM1");

            // Act
            await CompetitionChip(page, "SM2").ClickAsync();

            // Assert : dont le Match non daté (issue #158).
            await AssertMatchListAsync(page, count: 2, onlyCompetition: "SM2");

            // Act
            await CompetitionChip(page, "Tous").ClickAsync();

            // Assert
            await AssertMatchListAsync(page, count: 4);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    private static ILocator CompetitionChip(IPage page, string label) =>
        page.Locator(".competition-selector button", new PageLocatorOptions { HasTextString = label });

    /// <summary>
    /// Assertion unique pour la liste filtrée : nombre de cartes, toutes de la Compétition filtrée le cas échéant, et
    /// bouton "+ Créer un Match" toujours visible — une seule Équipe coachable, il ne dépend
    /// jamais du filtre (issue #160).
    /// </summary>
    private static async Task AssertMatchListAsync(IPage page, int count, string? onlyCompetition = null)
    {
        await Assertions.Expect(page.Locator(".card")).ToHaveCountAsync(count);
        if (onlyCompetition is not null)
        {
            await Assertions.Expect(page.Locator(".competition-pill")).ToHaveTextAsync(Enumerable.Repeat(onlyCompetition, count).ToArray());
        }

        await Assertions.Expect(page.Locator(".list-actions button", new PageLocatorOptions { HasTextString = "Créer" })).ToBeVisibleAsync();
    }

    /// <summary>
    /// Assertion unique pour une carte Match datée répondue : Réponse et roster, plus les deux
    /// champs propres à #22 (pastille de Compétition, adresse en lien Maps).
    /// </summary>
    private static async Task AssertDatedCardAsync(IPage page, int cardIndex, string expectedResponse, int present, int absent)
    {
        await AssertRespondedAsync(page, cardIndex, expectedResponse, present, absent);

        var card = GetCard(page, cardIndex);
        await Assertions.Expect(card.Locator(".competition-pill")).ToHaveTextAsync(new Regex("^SM[12]$"));
        await Assertions.Expect(card.Locator(".where a")).ToHaveAttributeAsync("href", new Regex("^https://www\\.google\\.com/maps/search"));
    }
}

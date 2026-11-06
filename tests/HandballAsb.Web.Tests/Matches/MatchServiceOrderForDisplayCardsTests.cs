using HandballAsb.Web.Matches;
using HandballAsb.Web.Models;

namespace HandballAsb.Web.Tests.Matches;

/// <summary>
/// Tests unitaires de l'overload <c>MatchService.OrderForDisplay(IReadOnlyList&lt;MatchCardViewModel&gt;)</c>
/// (issue #160) — même tri que l'overload <c>MatchRow</c> (voir <see cref="MatchServiceOrderForDisplayTests"/>),
/// mais appliqué à la vue combinée multi-Équipe (chaque Équipe fournit déjà ses cartes triées via
/// <c>LoadUpcomingAsync</c>, il reste à re-trier l'union). Pure, aucun accès Supabase, donc testable
/// directement.
/// </summary>
public class MatchServiceOrderForDisplayCardsTests
{
    private static MatchCardViewModel Card(DateTime? startsAt, string opponent, DateTime? estimatedWindowStart = null) => new(
        MatchId: Guid.NewGuid(),
        StartsAt: startsAt,
        CompetitionId: Guid.NewGuid(),
        CompetitionLabel: "?",
        Opponent: opponent,
        IsHome: true,
        Location: null,
        LocationLat: null,
        LocationLon: null,
        EstimatedWindowStart: estimatedWindowStart,
        EstimatedWindowEnd: null,
        Source: MatchSource.Manual,
        Cancelled: false,
        Finished: false,
        InProgress: false,
        TeamId: Guid.NewGuid(),
        PresentPlayers: [],
        AbsentNames: [],
        UnknownNames: [],
        MyResponse: null);

    [Fact]
    public void MelangeDeuxEquipes_TrieParDateEffectiveToutesEquipesConfondues()
    {
        // Arrange — issue #160 : "Tous" fusionne les Matchs de plusieurs Équipes dans une seule
        // liste, triée par date effective indépendamment de l'Équipe d'origine.
        var lointain = Card(new DateTime(2026, 12, 1), "Lointain");
        var proche = Card(new DateTime(2026, 11, 1), "Proche");

        // Act
        var ordered = MatchService.OrderForDisplay([lointain, proche]);

        // Assert
        Assert.Equal(["Proche", "Lointain"], ordered.Select(m => m.Opponent));
    }

    [Fact]
    public void MatchSansDateNiFenetreEstimee_PasseApresLesAutres()
    {
        // Arrange
        var sansDate = Card(null, "SansDate");
        var date = Card(new DateTime(2026, 11, 1), "Date");

        // Act
        var ordered = MatchService.OrderForDisplay([sansDate, date]);

        // Assert
        Assert.Equal(["Date", "SansDate"], ordered.Select(m => m.Opponent));
    }

    [Fact]
    public void DepartageLesMatchsDeMemeDateParNomDAdversaire()
    {
        // Arrange
        var date = new DateTime(2026, 11, 1);
        var zoe = Card(date, "Zoé");
        var alex = Card(date, "Alex");

        // Act
        var ordered = MatchService.OrderForDisplay([zoe, alex]);

        // Assert
        Assert.Equal(["Alex", "Zoé"], ordered.Select(m => m.Opponent));
    }

    [Fact]
    public void PrefereLaDateReelleALaFenetreEstimee()
    {
        // Arrange : la fenêtre estimée de "Date" est lointaine, mais sa date réelle prime.
        var date = Card(new DateTime(2026, 11, 1), "Date", estimatedWindowStart: new DateTime(2026, 12, 1));
        var autre = Card(new DateTime(2026, 11, 15), "Autre");

        // Act
        var ordered = MatchService.OrderForDisplay([autre, date]);

        // Assert
        Assert.Equal(["Date", "Autre"], ordered.Select(m => m.Opponent));
    }
}

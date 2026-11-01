using HandballAsb.Web.Matches;
using HandballAsb.Web.Models;

namespace HandballAsb.Web.Tests.Matches;

/// <summary>
/// Tests unitaires de <c>MatchService.OrderForDisplay</c> (issue #6) — pure, aucun accès Supabase,
/// donc testable directement.
/// </summary>
public class MatchServiceOrderForDisplayTests
{
    private static MatchRow Match(DateTime? startsAt, string opponent, DateTime? estimatedWindowStart = null) => new()
    {
        Id = Guid.NewGuid(),
        TeamId = Guid.NewGuid(),
        CompetitionId = Guid.NewGuid(),
        StartsAt = startsAt,
        EstimatedWindowStart = estimatedWindowStart,
        Opponent = opponent,
        Source = startsAt is not null || estimatedWindowStart is null ? MatchSource.Manual : MatchSource.FfhbScraping,
    };

    [Fact]
    public void TrieLesMatchsDatesDuPlusProcheAuPlusLointain()
    {
        // Arrange
        var lointain = Match(new DateTime(2026, 12, 1), "Lointain");
        var proche = Match(new DateTime(2026, 11, 1), "Proche");

        // Act
        var ordered = MatchService.OrderForDisplay([lointain, proche]);

        // Assert
        Assert.Equal(["Proche", "Lointain"], ordered.Select(m => m.Opponent));
    }

    [Fact]
    public void PlaceLesMatchsSansDateNiFenetreEstimeeApresLesAutres()
    {
        // Arrange
        var sansDate = Match(null, "SansDate");
        var date = Match(new DateTime(2026, 11, 1), "Date");

        // Act
        var ordered = MatchService.OrderForDisplay([sansDate, date]);

        // Assert
        Assert.Equal(["Date", "SansDate"], ordered.Select(m => m.Opponent));
    }

    [Fact]
    public void TrieDeuxMatchsSansDateParFenetreEstimeeCroissante()
    {
        // Arrange — issue #158 : comparable entre Compétitions parallèles d'une même Équipe (SM1/SM2).
        var fenetreLointaine = Match(null, "FenetreLointaine", estimatedWindowStart: new DateTime(2026, 10, 2));
        var fenetreProche = Match(null, "FenetreProche", estimatedWindowStart: new DateTime(2026, 9, 18));

        // Act
        var ordered = MatchService.OrderForDisplay([fenetreLointaine, fenetreProche]);

        // Assert
        Assert.Equal(["FenetreProche", "FenetreLointaine"], ordered.Select(m => m.Opponent));
    }

    [Fact]
    public void IntercaleUnMatchAFenetreEstimeeEntreDeuxMatchsDatesSelonSaFenetre()
    {
        // Arrange — tri unifié par starts_at ?? estimated_window_start (issue #158), comparable
        // entre un Match daté et un Match seulement estimé (ex. SM2 pas encore daté au milieu du
        // calendrier SM1).
        var avant = Match(new DateTime(2026, 9, 11), "Avant");
        var entreLesDeux = Match(null, "EntreLesDeux", estimatedWindowStart: new DateTime(2026, 9, 18));
        var apres = Match(new DateTime(2026, 9, 25), "Apres");

        // Act
        var ordered = MatchService.OrderForDisplay([apres, entreLesDeux, avant]);

        // Assert
        Assert.Equal(["Avant", "EntreLesDeux", "Apres"], ordered.Select(m => m.Opponent));
    }

    [Fact]
    public void DepartageLesMatchsDeMemeDateParNomDAdversaire()
    {
        // Arrange
        var date = new DateTime(2026, 11, 1);
        var zoe = Match(date, "Zoé");
        var alex = Match(date, "Alex");

        // Act
        var ordered = MatchService.OrderForDisplay([zoe, alex]);

        // Assert
        Assert.Equal(["Alex", "Zoé"], ordered.Select(m => m.Opponent));
    }

    [Fact]
    public void PrefereLaDateReelleALaFenetreEstimee()
    {
        // Arrange : la fenêtre estimée de "Date" est lointaine, mais sa date réelle prime.
        var date = Match(new DateTime(2026, 11, 1), "Date", estimatedWindowStart: new DateTime(2026, 12, 1));
        var autre = Match(new DateTime(2026, 11, 15), "Autre");

        // Act
        var ordered = MatchService.OrderForDisplay([autre, date]);

        // Assert
        Assert.Equal(["Date", "Autre"], ordered.Select(m => m.Opponent));
    }
}

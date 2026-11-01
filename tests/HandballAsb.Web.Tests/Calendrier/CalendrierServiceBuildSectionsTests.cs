using HandballAsb.Web.Calendrier;

namespace HandballAsb.Web.Tests.Calendrier;

/// <summary>
/// Tests unitaires de <c>CalendrierService.BuildSections</c> (issue #190) : regroupement par jour
/// exact, sous-sections "Jour à confirmer"/"À confirmer", filtrage des Matchs annulés/passés. Pure,
/// aucun accès Supabase, donc testable directement.
/// </summary>
public class CalendrierServiceBuildSectionsTests
{
    // 20 septembre 2026, avant tout Match utilisé ci-dessous.
    private static readonly DateTime Now = new(2026, 9, 20, 0, 0, 0, DateTimeKind.Utc);

    private static CalendrierMatchRow Match(
        DateTime? startsAt = null,
        DateTime? estimatedWindowStart = null,
        DateTime? estimatedWindowEnd = null,
        string teamName = "SM",
        string competitionLabel = "SM1",
        string? opponent = "Adversaire",
        bool? isHome = true,
        bool cancelled = false) => new(
        Guid.NewGuid(),
        startsAt,
        estimatedWindowStart,
        estimatedWindowEnd,
        teamName,
        competitionLabel,
        opponent,
        isHome,
        cancelled);

    [Fact]
    public void UnSeulMatchDate_CreeUneSectionJourUnique()
    {
        // Arrange — 26 septembre 2026 18h UTC = samedi, aucune conversion de fuseau nécessaire pour
        // que ce test reste indépendant de ParisCalendar.TimeZone.
        var match = Match(startsAt: new DateTime(2026, 9, 26, 18, 0, 0, DateTimeKind.Utc));

        // Act
        var sections = CalendrierService.BuildSections([match], Now);

        // Assert
        var section = Assert.Single(sections);
        Assert.Equal(CalendrierSectionKind.Day, section.Kind);
    }

    [Fact]
    public void DeuxMatchsJoursDifferents_UneSectionParJourTrieeChronologiquement()
    {
        // Arrange
        var lointain = Match(startsAt: new DateTime(2026, 10, 3, 18, 0, 0, DateTimeKind.Utc), opponent: "Lointain");
        var proche = Match(startsAt: new DateTime(2026, 9, 26, 18, 0, 0, DateTimeKind.Utc), opponent: "Proche");

        // Act
        var sections = CalendrierService.BuildSections([lointain, proche], Now);

        // Assert
        Assert.Equal(["Proche", "Lointain"], sections.Select(s => s.Matches.Single().Opponent));
    }

    [Fact]
    public void MemeJourDeuxMatchsHeuresDifferentes_MemeSectionTrieeParHeure()
    {
        // Arrange
        var tard = Match(startsAt: new DateTime(2026, 9, 26, 18, 0, 0, DateTimeKind.Utc), opponent: "Tard");
        var tot = Match(startsAt: new DateTime(2026, 9, 26, 14, 0, 0, DateTimeKind.Utc), opponent: "Tôt");

        // Act
        var sections = CalendrierService.BuildSections([tard, tot], Now);

        // Assert
        var section = Assert.Single(sections);
        Assert.Equal(["Tôt", "Tard"], section.Matches.Select(m => m.Opponent));
    }

    [Fact]
    public void MatchAnnule_ExcluDuCalendrier()
    {
        // Arrange
        var annule = Match(startsAt: new DateTime(2026, 9, 26, 18, 0, 0, DateTimeKind.Utc), cancelled: true);

        // Act
        var sections = CalendrierService.BuildSections([annule], Now);

        // Assert
        Assert.Empty(sections);
    }

    [Fact]
    public void MatchDejaPasse_ExcluDuCalendrier()
    {
        // Arrange
        var passe = Match(startsAt: new DateTime(2026, 9, 1, 18, 0, 0, DateTimeKind.Utc));

        // Act
        var sections = CalendrierService.BuildSections([passe], Now);

        // Assert
        Assert.Empty(sections);
    }

    [Fact]
    public void MatchSansAucuneDate_CreeUneSectionAConfirmerEnDernier()
    {
        // Arrange
        var date = Match(startsAt: new DateTime(2026, 9, 26, 18, 0, 0, DateTimeKind.Utc));
        var sansDate = Match();

        // Act
        var sections = CalendrierService.BuildSections([sansDate, date], Now);

        // Assert
        Assert.Collection(sections,
            s => Assert.Equal(CalendrierSectionKind.Day, s.Kind),
            s =>
            {
                Assert.Equal(CalendrierSectionKind.AConfirmer, s.Kind);
                Assert.Null(s.Date);
                Assert.Same(sansDate, Assert.Single(s.Matches));
            });
    }

    [Fact]
    public void PlusieursMatchsSansAucuneDate_TriesParEquipePuisCompetition()
    {
        // Arrange
        var sm2 = Match(teamName: "SM", competitionLabel: "SM2");
        var babyHand = Match(teamName: "BabyHand", competitionLabel: "BabyHand");
        var sm1 = Match(teamName: "SM", competitionLabel: "SM1");

        // Act
        var sections = CalendrierService.BuildSections([sm2, babyHand, sm1], Now);

        // Assert
        var section = Assert.Single(sections);
        Assert.Equal(["BabyHand", "SM", "SM"], section.Matches.Select(m => m.TeamName));
    }

    [Fact]
    public void MatchFenetreEstimeeSeule_CreeUneSectionJourAConfirmer()
    {
        // Arrange — Journée FFHB vendredi 25 au dimanche 27 septembre 2026.
        var estime = Match(
            estimatedWindowStart: new DateTime(2026, 9, 25),
            estimatedWindowEnd: new DateTime(2026, 9, 27));

        // Act
        var sections = CalendrierService.BuildSections([estime], Now);

        // Assert
        var section = Assert.Single(sections);
        Assert.Equal(CalendrierSectionKind.JourAConfirmer, section.Kind);
    }

    [Fact]
    public void MatchFenetreEstimeeSeule_ApparaitApresLesJoursReelsDeSonWeekendEstime()
    {
        // Arrange — le samedi 26 septembre 2026 a déjà un Match daté ; le Match à fenêtre estimée
        // vendredi-dimanche du même weekend doit apparaître après ce jour réel.
        var samediReel = Match(startsAt: new DateTime(2026, 9, 26, 18, 0, 0, DateTimeKind.Utc), opponent: "Réel");
        var estime = Match(
            estimatedWindowStart: new DateTime(2026, 9, 25),
            estimatedWindowEnd: new DateTime(2026, 9, 27),
            opponent: "Estimé");
        var lundiSuivant = Match(startsAt: new DateTime(2026, 9, 28, 18, 0, 0, DateTimeKind.Utc), opponent: "LundiSuivant");

        // Act
        var sections = CalendrierService.BuildSections([lundiSuivant, estime, samediReel], Now);

        // Assert
        Assert.Collection(sections,
            s => Assert.Equal("Réel", Assert.Single(s.Matches).Opponent),
            s =>
            {
                Assert.Equal(CalendrierSectionKind.JourAConfirmer, s.Kind);
                Assert.Equal("Estimé", Assert.Single(s.Matches).Opponent);
            },
            s => Assert.Equal("LundiSuivant", Assert.Single(s.Matches).Opponent));
    }

    [Fact]
    public void PlusieursMatchsMemeWeekendEstime_TriesParEquipePuisCompetition()
    {
        // Arrange
        var sm2 = Match(teamName: "SM", competitionLabel: "SM2", estimatedWindowStart: new DateTime(2026, 9, 25), estimatedWindowEnd: new DateTime(2026, 9, 27));
        var sm1 = Match(teamName: "SM", competitionLabel: "SM1", estimatedWindowStart: new DateTime(2026, 9, 25), estimatedWindowEnd: new DateTime(2026, 9, 27));

        // Act
        var sections = CalendrierService.BuildSections([sm2, sm1], Now);

        // Assert
        var section = Assert.Single(sections);
        Assert.Equal(["SM1", "SM2"], section.Matches.Select(m => m.CompetitionLabel));
    }

    [Fact]
    public void MatchFenetreEstimeeSeule_ApparaitApresLeMatchDatePrecisementLeDimancheDeSonWeekend()
    {
        // Arrange — l'ancre du "Jour à confirmer" est le dimanche : à date égale avec un Match daté
        // ce dimanche, le jour réel passe d'abord.
        var estime = Match(
            estimatedWindowStart: new DateTime(2026, 9, 25),
            estimatedWindowEnd: new DateTime(2026, 9, 27),
            opponent: "Estimé");
        var dimancheReel = Match(startsAt: new DateTime(2026, 9, 27, 14, 0, 0, DateTimeKind.Utc), opponent: "Réel");

        // Act
        var sections = CalendrierService.BuildSections([estime, dimancheReel], Now);

        // Assert
        Assert.Equal(
            [CalendrierSectionKind.Day, CalendrierSectionKind.JourAConfirmer],
            sections.Select(s => s.Kind));
    }
}

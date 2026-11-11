using HandballAsb.Web.Calendrier;

namespace HandballAsb.Web.Tests.Calendrier;

/// <summary>
/// Tests unitaires de <c>CalendrierService.BuildBlockCopyText</c> (issue #199) : texte du cadre
/// copié dans le presse-papier (icône de copie sur les cadres Weekend/SoloDay), reprenant le format
/// écran (en-tête de jour, préfixe heure, ligne matchup). Pure — testée directement en unitaire.
/// </summary>
public class CalendrierServiceBuildBlockCopyTextTests
{
    private static CalendrierMatchRow Match(
        DateTime startsAt, string opponent = "FC Adversaire", string teamName = "SM", string competitionLabel = "SM1", bool? isHome = true) => new(
        Guid.NewGuid(),
        startsAt,
        null,
        null,
        teamName,
        competitionLabel,
        opponent,
        isHome,
        false);

    [Fact]
    public void UnSeulJourUnSeulMatch_UneLigneEnTeteUneLigneMatch()
    {
        // Arrange — samedi 26 septembre 2026, 18h locale (16h UTC, hors DST).
        var match = Match(new DateTime(2026, 9, 26, 16, 0, 0, DateTimeKind.Utc));
        var section = new CalendrierSection.Day(new DateTime(2026, 9, 26), [match]);
        var block = new CalendrierBlock.Weekend([section]);

        // Act
        var text = CalendrierService.BuildBlockCopyText(block);

        // Assert
        Assert.Equal("Samedi 26 Septembre\n18h00 : SM1 vs FC Adversaire", text);
    }

    [Fact]
    public void MemeJourPlusieursMatchs_UneLigneParMatchApresLEnTete()
    {
        // Arrange — samedi 26 septembre 2026, deux Matchs d'Équipes différentes.
        var premier = Match(new DateTime(2026, 9, 26, 16, 0, 0, DateTimeKind.Utc), opponent: "Premier", teamName: "SM", competitionLabel: "SM1");
        var second = Match(new DateTime(2026, 9, 26, 8, 0, 0, DateTimeKind.Utc), opponent: "Second", teamName: "SF", competitionLabel: "SF1");
        var section = new CalendrierSection.Day(new DateTime(2026, 9, 26), [second, premier]);
        var block = new CalendrierBlock.Weekend([section]);

        // Act
        var text = CalendrierService.BuildBlockCopyText(block);

        // Assert
        Assert.Equal("Samedi 26 Septembre\n10h00 : SF1 vs Second\n18h00 : SM1 vs Premier", text);
    }

    [Fact]
    public void WeekendSurDeuxJours_LigneVideEntreLesDeuxJours()
    {
        // Arrange — samedi 26 et dimanche 27 septembre 2026, même cadre Weekend.
        var samedi = Match(new DateTime(2026, 9, 26, 16, 0, 0, DateTimeKind.Utc), opponent: "Samedi");
        var dimanche = Match(new DateTime(2026, 9, 27, 8, 0, 0, DateTimeKind.Utc), opponent: "Dimanche");
        var sectionSamedi = new CalendrierSection.Day(new DateTime(2026, 9, 26), [samedi]);
        var sectionDimanche = new CalendrierSection.Day(new DateTime(2026, 9, 27), [dimanche]);
        var block = new CalendrierBlock.Weekend([sectionSamedi, sectionDimanche]);

        // Act
        var text = CalendrierService.BuildBlockCopyText(block);

        // Assert
        Assert.Equal(
            "Samedi 26 Septembre\n18h00 : SM1 vs Samedi\n\nDimanche 27 Septembre\n10h00 : SM1 vs Dimanche",
            text);
    }

    [Fact]
    public void JourAConfirmerDansUnCadreWeekend_EnTeteEtHeureAConfirmer()
    {
        // Arrange — Match à fenêtre estimée seule (Journée FFHB), rattaché à un cadre Weekend.
        var match = Match(new DateTime(2026, 9, 26, 16, 0, 0, DateTimeKind.Utc), opponent: "Estimé");
        var section = new CalendrierSection.JourAConfirmer(new DateTime(2026, 9, 27), [match]);
        var block = new CalendrierBlock.Weekend([section]);

        // Act
        var text = CalendrierService.BuildBlockCopyText(block);

        // Assert
        Assert.Equal("Jour à confirmer\nHeure à confirmer : SM1 vs Estimé", text);
    }

    [Fact]
    public void JourDeSemaineIsole_EnTeteDuJourEtSesMatchs()
    {
        // Arrange — mardi 29 septembre 2026, 18h locale (16h UTC).
        var match = Match(new DateTime(2026, 9, 29, 16, 0, 0, DateTimeKind.Utc), opponent: "Mardi");
        var block = new CalendrierBlock.SoloDay(new CalendrierSection.Day(new DateTime(2026, 9, 29), [match]));

        // Act
        var text = CalendrierService.BuildBlockCopyText(block);

        // Assert
        Assert.Equal("Mardi 29 Septembre\n18h00 : SM1 vs Mardi", text);
    }

    [Fact]
    public void SectionAConfirmer_EnTeteEtHeureAConfirmer()
    {
        // Arrange — Match sans aucune date, dans le bloc final "À confirmer".
        var match = Match(new DateTime(2026, 9, 26, 16, 0, 0, DateTimeKind.Utc), opponent: "SansDate");
        var block = new CalendrierBlock.Tail(new CalendrierSection.AConfirmer([match]));

        // Act
        var text = CalendrierService.BuildBlockCopyText(block);

        // Assert
        Assert.Equal("À confirmer\nHeure à confirmer : SM1 vs SansDate", text);
    }
}

using HandballAsb.Web.Calendrier;

namespace HandballAsb.Web.Tests.Calendrier;

/// <summary>
/// Tests unitaires de <c>CalendrierService.GroupIntoBlocks</c> (issue #194) : regroupement des
/// <see cref="CalendrierSection"/> déjà construites par <c>BuildSections</c> en
/// <see cref="CalendrierBlock"/> Weekend/SoloDay/Tail. Pure, aucun accès Supabase, donc testable
/// directement.
/// </summary>
public class CalendrierServiceGroupIntoBlocksTests
{
    // 20 septembre 2026, avant tout Match utilisé ci-dessous.
    private static readonly DateTime Now = new(2026, 9, 20, 0, 0, 0, DateTimeKind.Utc);

    private static CalendrierMatchRow Match(
        DateTime? startsAt = null,
        DateTime? estimatedWindowStart = null,
        DateTime? estimatedWindowEnd = null,
        string opponent = "Adversaire") => new(
        Guid.NewGuid(),
        startsAt,
        estimatedWindowStart,
        estimatedWindowEnd,
        "SM",
        "SM1",
        opponent,
        true,
        false);

    private static IReadOnlyList<CalendrierBlock> Blocks(params CalendrierMatchRow[] matches) =>
        CalendrierService.GroupIntoBlocks(CalendrierService.BuildSections(matches, Now));

    [Fact]
    public void JourDeSemaineIsole_EstUnBlocSoloDay()
    {
        // Arrange — 29 septembre 2026 = mardi.
        var match = Match(startsAt: new DateTime(2026, 9, 29, 16, 0, 0, DateTimeKind.Utc));

        // Act
        var blocks = Blocks(match);

        // Assert
        Assert.Equal(CalendrierBlockKind.SoloDay, Assert.Single(blocks).Kind);
    }

    [Fact]
    public void UnSeulJourDeWeekend_EstUnBlocWeekendAPartEntiere()
    {
        // Arrange — 26 septembre 2026 = samedi, aucun autre Match ce weekend-là.
        var match = Match(startsAt: new DateTime(2026, 9, 26, 18, 0, 0, DateTimeKind.Utc));

        // Act
        var blocks = Blocks(match);

        // Assert
        Assert.Equal(CalendrierBlockKind.Weekend, Assert.Single(blocks).Kind);
    }

    [Fact]
    public void SamediEtDimancheMemeWeekend_PartagentUnMemeBlocWeekend()
    {
        // Arrange — samedi 24 et dimanche 25 octobre 2026, même weekend civil.
        var samedi = Match(startsAt: new DateTime(2026, 10, 24, 18, 0, 0, DateTimeKind.Utc), opponent: "Samedi");
        var dimanche = Match(startsAt: new DateTime(2026, 10, 25, 14, 0, 0, DateTimeKind.Utc), opponent: "Dimanche");

        // Act
        var blocks = Blocks(dimanche, samedi);

        // Assert
        var block = Assert.Single(blocks);
        Assert.Equal(CalendrierBlockKind.Weekend, block.Kind);
        Assert.Equal(["Samedi", "Dimanche"], block.Sections.Select(s => Assert.Single(s.Matches).Opponent));
    }

    [Fact]
    public void JourAConfirmerMemeWeekendQuUnJourReel_RejointLeMemeBlocWeekend()
    {
        // Arrange — le samedi 24 octobre 2026 a déjà un Match daté ; le "Jour à confirmer" du même
        // weekend (Journée FFHB vendredi-dimanche) doit rejoindre son bloc plutôt qu'en créer un autre.
        var reel = Match(startsAt: new DateTime(2026, 10, 24, 18, 0, 0, DateTimeKind.Utc), opponent: "Réel");
        var estime = Match(
            estimatedWindowStart: new DateTime(2026, 10, 23),
            estimatedWindowEnd: new DateTime(2026, 10, 25),
            opponent: "Estimé");

        // Act
        var blocks = Blocks(estime, reel);

        // Assert
        var block = Assert.Single(blocks);
        Assert.Equal(CalendrierBlockKind.Weekend, block.Kind);
        Assert.Equal(2, block.Sections.Count);
    }

    [Fact]
    public void MatchsSansAucuneDate_FormentUnBlocTailSepare()
    {
        // Arrange
        var date = Match(startsAt: new DateTime(2026, 9, 26, 18, 0, 0, DateTimeKind.Utc));
        var sansDate = Match();

        // Act
        var blocks = Blocks(sansDate, date);

        // Assert
        Assert.Collection(blocks,
            b => Assert.Equal(CalendrierBlockKind.Weekend, b.Kind),
            b =>
            {
                Assert.Equal(CalendrierBlockKind.Tail, b.Kind);
                Assert.Equal(CalendrierSectionKind.AConfirmer, Assert.Single(b.Sections).Kind);
            });
    }

    [Fact]
    public void JourDeSemaineEntreDeuxWeekends_NeRejointNiLunNiLautre()
    {
        // Arrange — samedi 26 septembre, mardi 29 septembre, samedi 3 octobre 2026 : trois blocs
        // distincts, le mardi ne doit fusionner avec aucun des deux weekends qui l'entourent.
        var samedi = Match(startsAt: new DateTime(2026, 9, 26, 18, 0, 0, DateTimeKind.Utc), opponent: "Samedi");
        var mardi = Match(startsAt: new DateTime(2026, 9, 29, 18, 0, 0, DateTimeKind.Utc), opponent: "Mardi");
        var samediSuivant = Match(startsAt: new DateTime(2026, 10, 3, 18, 0, 0, DateTimeKind.Utc), opponent: "SamediSuivant");

        // Act
        var blocks = Blocks(samediSuivant, mardi, samedi);

        // Assert
        Assert.Collection(blocks,
            b => Assert.Equal(CalendrierBlockKind.Weekend, b.Kind),
            b => Assert.Equal(CalendrierBlockKind.SoloDay, b.Kind),
            b => Assert.Equal(CalendrierBlockKind.Weekend, b.Kind));
    }
}

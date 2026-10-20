using HandballAsb.Web.Members;

namespace HandballAsb.Web.Tests.Members;

/// <summary>
/// Tests unitaires de <c>AttendanceStatsSorter.Sort</c> (issue #121, boutons de tri de l'écran
/// Statistiques) — pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class AttendanceStatsSorterTests
{
    private static readonly Guid Sm1Id = Guid.NewGuid();
    private static readonly Guid Sm2Id = Guid.NewGuid();

    // `selections` = Sélections en SM1 ; SM2 optionnel pour distinguer les colonnes entre elles.
    private static AttendanceStatsRow Row(
        string displayName, int present, int total, int selections, int responded = 0, int totalRdv = 0,
        int sm2Selections = 0) =>
        new(Guid.NewGuid(), displayName, present, total,
            [new CompetitionSelectionStat(Sm1Id, "SM1", selections, 10), new CompetitionSelectionStat(Sm2Id, "SM2", sm2Selections, 10)],
            responded, totalRdv);

    [Fact]
    public void ParDefaut_TriParNomAffiche()
    {
        // Arrange
        var rows = new[] { Row("Zoé", 0, 0, 0), Row("Alex", 0, 0, 0) };

        // Act
        var sorted = AttendanceStatsSorter.Sort(rows, AttendanceStatsSortColumn.DisplayName, descending: false);

        // Assert
        Assert.Equal(["Alex", "Zoé"], sorted.Select(r => r.DisplayName));
    }

    [Fact]
    public void NomAffiche_Descendant_InverseLOrdre()
    {
        // Arrange
        var rows = new[] { Row("Alex", 0, 0, 0), Row("Zoé", 0, 0, 0) };

        // Act
        var sorted = AttendanceStatsSorter.Sort(rows, AttendanceStatsSortColumn.DisplayName, descending: true);

        // Assert
        Assert.Equal(["Zoé", "Alex"], sorted.Select(r => r.DisplayName));
    }

    [Fact]
    public void TauxDePresence_TrieParRatioPasParNumerateurBrut()
    {
        // Arrange : Alex 1/2 = 50 %, Zoé 3/4 = 75 % — le numérateur brut d'Alex (1) serait pourtant
        // plus petit dans les deux cas, ce test distingue un tri par ratio d'un tri par numérateur.
        var rows = new[] { Row("Zoé", 3, 4, 0), Row("Alex", 1, 2, 0) };

        // Act
        var sorted = AttendanceStatsSorter.Sort(rows, AttendanceStatsSortColumn.AttendanceRate, descending: false);

        // Assert
        Assert.Equal(["Alex", "Zoé"], sorted.Select(r => r.DisplayName));
    }

    [Fact]
    public void TauxDePresence_AucunEntrainementPasse_TraiteCommeZeroPourCent()
    {
        // Arrange : 0/0 (pas encore d'Entraînement passé) doit se classer avec un 0 % réel, pas à part.
        var rows = new[] { Row("ZeroReel", 0, 4, 0), Row("SansEntrainement", 0, 0, 0) };

        // Act
        var sorted = AttendanceStatsSorter.Sort(rows, AttendanceStatsSortColumn.AttendanceRate, descending: false);

        // Assert : égalité de ratio (0.0) — départage par nom affiché (ordre alphabétique).
        Assert.Equal(["SansEntrainement", "ZeroReel"], sorted.Select(r => r.DisplayName));
    }

    [Fact]
    public void Selections_Descendant_TrieDuPlusSelectionneAuMoins()
    {
        // Arrange
        var rows = new[] { Row("Alex", 0, 0, 2), Row("Zoé", 0, 0, 5) };

        // Act
        var sorted = AttendanceStatsSorter.Sort(rows, AttendanceStatsSortColumn.CompetitionSelections, descending: true, Sm1Id);

        // Assert
        Assert.Equal(["Zoé", "Alex"], sorted.Select(r => r.DisplayName));
    }

    [Fact]
    public void Selections_TrieSurLaCompetitionDemandeeSeulement()
    {
        // Arrange : Alex mène en SM1, Zoé mène en SM2 — le tri SM2 ne doit pas regarder SM1.
        var rows = new[] { Row("Alex", 0, 0, selections: 5, sm2Selections: 1), Row("Zoé", 0, 0, selections: 1, sm2Selections: 4) };

        // Act
        var sorted = AttendanceStatsSorter.Sort(rows, AttendanceStatsSortColumn.CompetitionSelections, descending: true, Sm2Id);

        // Assert
        Assert.Equal(["Zoé", "Alex"], sorted.Select(r => r.DisplayName));
    }

    [Fact]
    public void Fiabilite_TrieParRatioPasParNumerateurBrut()
    {
        // Arrange : Alex 1/2 = 50 %, Zoé 3/4 = 75 % — mêmes valeurs que le test Taux de présence,
        // sur les compteurs Fiabilité cette fois.
        var rows = new[] { Row("Zoé", 0, 0, 0, 3, 4), Row("Alex", 0, 0, 0, 1, 2) };

        // Act
        var sorted = AttendanceStatsSorter.Sort(rows, AttendanceStatsSortColumn.ReliabilityRate, descending: false);

        // Assert
        Assert.Equal(["Alex", "Zoé"], sorted.Select(r => r.DisplayName));
    }

    [Fact]
    public void Autre_Descendant_TrieSurLesSelectionsAutre()
    {
        // Arrange : Alex mène en SM1, Zoé en Autre — le tri Autre ne doit regarder que la colonne Autre.
        var rows = new[]
        {
            Row("Alex", 0, 0, selections: 5) with { OtherSelections = new OtherSelectionStat(1, 3) },
            Row("Zoé", 0, 0, selections: 0) with { OtherSelections = new OtherSelectionStat(2, 3) },
        };

        // Act
        var sorted = AttendanceStatsSorter.Sort(rows, AttendanceStatsSortColumn.OtherSelections, descending: true);

        // Assert
        Assert.Equal(["Zoé", "Alex"], sorted.Select(r => r.DisplayName));
    }

    [Fact]
    public void Autre_SansMatchCreeALaMain_TraiteCommeZeroSelection()
    {
        // Arrange : OtherSelections null (aucun Match créé à la main) se classe comme 0 Sélection, départagé par le nom.
        var rows = new[]
        {
            Row("Zoé", 0, 0, 0) with { OtherSelections = new OtherSelectionStat(1, 1) },
            Row("Bea", 0, 0, 0),
            Row("Alex", 0, 0, 0) with { OtherSelections = new OtherSelectionStat(0, 1) },
        };

        // Act
        var sorted = AttendanceStatsSorter.Sort(rows, AttendanceStatsSortColumn.OtherSelections, descending: false);

        // Assert
        Assert.Equal(["Alex", "Bea", "Zoé"], sorted.Select(r => r.DisplayName));
    }
}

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

    // Alex a 1/2 (50 %, produit 2), Zoé a 3/10 (30 %, produit 30) : l'ordre par taux (Zoé, Alex) diffère
    // de l'ordre par nom (Alex, Zoé) et de celui d'un produit ou d'un numérateur brut.
    private static AttendanceStatsRow[] TauxALOppose(Func<string, int, int, AttendanceStatsRow> build) =>
        [build("Alex", 1, 2), build("Zoé", 3, 10)];

    [Fact]
    public void TauxDePresence_Croissant_TrieParTauxEtNonParNom()
    {
        // Arrange
        var rows = TauxALOppose((name, num, den) => Row(name, num, den, 0));

        // Act
        var sorted = AttendanceStatsSorter.Sort(rows, AttendanceStatsSortColumn.AttendanceRate, descending: false);

        // Assert
        Assert.Equal(["Zoé", "Alex"], sorted.Select(r => r.DisplayName));
    }

    [Fact]
    public void TauxDePresence_Descendant_TrieDuPlusHautAuPlusBas()
    {
        // Arrange
        var rows = TauxALOppose((name, num, den) => Row(name, num, den, 0));

        // Act
        var sorted = AttendanceStatsSorter.Sort(rows, AttendanceStatsSortColumn.AttendanceRate, descending: true);

        // Assert
        Assert.Equal(["Alex", "Zoé"], sorted.Select(r => r.DisplayName));
    }

    [Fact]
    public void TauxDePresence_AucunEntrainementPasse_NePasseJamaisAvantUnZeroPourCentReel()
    {
        // Arrange : 0/0 doit valoir 0 % (pas NaN, qui se classerait avant tout) ; l'égalité se joue au nom.
        var rows = new[] { Row("Zoé", 0, 0, 0), Row("Alex", 0, 4, 0) };

        // Act
        var sorted = AttendanceStatsSorter.Sort(rows, AttendanceStatsSortColumn.AttendanceRate, descending: false);

        // Assert
        Assert.Equal(["Alex", "Zoé"], sorted.Select(r => r.DisplayName));
    }

    [Fact]
    public void Fiabilite_Croissant_TrieParTauxEtNonParNom()
    {
        // Arrange
        var rows = TauxALOppose((name, num, den) => Row(name, 0, 0, 0, num, den));

        // Act
        var sorted = AttendanceStatsSorter.Sort(rows, AttendanceStatsSortColumn.ReliabilityRate, descending: false);

        // Assert
        Assert.Equal(["Zoé", "Alex"], sorted.Select(r => r.DisplayName));
    }

    [Fact]
    public void Fiabilite_Descendant_TrieDuPlusHautAuPlusBas()
    {
        // Arrange
        var rows = TauxALOppose((name, num, den) => Row(name, 0, 0, 0, num, den));

        // Act
        var sorted = AttendanceStatsSorter.Sort(rows, AttendanceStatsSortColumn.ReliabilityRate, descending: true);

        // Assert
        Assert.Equal(["Alex", "Zoé"], sorted.Select(r => r.DisplayName));
    }

    [Fact]
    public void Fiabilite_AucunRdvPasse_NePasseJamaisAvantUnZeroPourCentReel()
    {
        // Arrange
        var rows = new[] { Row("Zoé", 0, 0, 0, 0, 0), Row("Alex", 0, 0, 0, 0, 4) };

        // Act
        var sorted = AttendanceStatsSorter.Sort(rows, AttendanceStatsSortColumn.ReliabilityRate, descending: false);

        // Assert
        Assert.Equal(["Alex", "Zoé"], sorted.Select(r => r.DisplayName));
    }

    [Fact]
    public void Selections_Croissant_TrieDuMoinsAuPlusSelectionne()
    {
        // Arrange
        var rows = new[] { Row("Alex", 0, 0, 5), Row("Zoé", 0, 0, 2) };

        // Act
        var sorted = AttendanceStatsSorter.Sort(rows, AttendanceStatsSortColumn.CompetitionSelections, descending: false, Sm1Id);

        // Assert
        Assert.Equal(["Zoé", "Alex"], sorted.Select(r => r.DisplayName));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Selections_EgaliteDeSelections_DepartageParNom(bool descending)
    {
        // Arrange
        var rows = new[] { Row("Zoé", 0, 0, 3), Row("Alex", 0, 0, 3) };

        // Act
        var sorted = AttendanceStatsSorter.Sort(rows, AttendanceStatsSortColumn.CompetitionSelections, descending, Sm1Id);

        // Assert
        Assert.Equal(["Alex", "Zoé"], sorted.Select(r => r.DisplayName));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Autre_EgaliteDeSelections_DepartageParNom(bool descending)
    {
        // Arrange
        var rows = new[]
        {
            Row("Zoé", 0, 0, 0) with { OtherSelections = new OtherSelectionStat(2, 3) },
            Row("Alex", 0, 0, 0) with { OtherSelections = new OtherSelectionStat(2, 3) },
        };

        // Act
        var sorted = AttendanceStatsSorter.Sort(rows, AttendanceStatsSortColumn.OtherSelections, descending);

        // Assert
        Assert.Equal(["Alex", "Zoé"], sorted.Select(r => r.DisplayName));
    }

    [Theory]
    [InlineData(AttendanceStatsSortColumn.AttendanceRate)]
    [InlineData(AttendanceStatsSortColumn.ReliabilityRate)]
    public void TauxEgaux_DepartageParNom_EnCroissantEtEnDescendant(AttendanceStatsSortColumn column)
    {
        // Arrange
        var rows = new[] { Row("Zoé", 1, 2, 0, 1, 2), Row("Alex", 1, 2, 0, 1, 2) };

        // Act
        var croissant = AttendanceStatsSorter.Sort(rows, column, descending: false);
        var descendant = AttendanceStatsSorter.Sort(rows, column, descending: true);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(["Alex", "Zoé"], croissant.Select(r => r.DisplayName)),
            () => Assert.Equal(["Alex", "Zoé"], descendant.Select(r => r.DisplayName)));
    }

    [Fact]
    public void Selections_CompetitionAbsenteDeLaLigne_CompteZeroSelection()
    {
        // Arrange : Zoé n'a aucune stat de Compétition, Alex a des Sélections dans une autre.
        var rows = new[]
        {
            Row("Alex", 0, 0, 5),
            new AttendanceStatsRow(Guid.NewGuid(), "Zoé", 0, 0, [], 0, 0),
        };

        // Act
        var sorted = AttendanceStatsSorter.Sort(rows, AttendanceStatsSortColumn.CompetitionSelections, descending: false, Guid.NewGuid());

        // Assert : égalité à 0, départagée par le nom.
        Assert.Equal(["Alex", "Zoé"], sorted.Select(r => r.DisplayName));
    }
}

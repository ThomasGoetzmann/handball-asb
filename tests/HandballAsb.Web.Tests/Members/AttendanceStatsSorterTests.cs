using HandballAsb.Web.Members;

namespace HandballAsb.Web.Tests.Members;

/// <summary>
/// Tests unitaires de <c>AttendanceStatsSorter.Sort</c> (issue #121, boutons de tri de l'écran
/// Statistiques) — pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class AttendanceStatsSorterTests
{
    private static AttendanceStatsRow Row(
        string displayName, int present, int total, int selections, int responded = 0, int totalRdv = 0) =>
        new(Guid.NewGuid(), displayName, present, total, selections, responded, totalRdv);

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
        var sorted = AttendanceStatsSorter.Sort(rows, AttendanceStatsSortColumn.SelectionCount, descending: true);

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
}

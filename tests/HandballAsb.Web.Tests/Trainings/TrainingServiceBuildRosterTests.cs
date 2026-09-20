using HandballAsb.Web.Trainings;

namespace HandballAsb.Web.Tests.Trainings;

/// <summary>
/// Tests unitaires de <c>TrainingService.BuildRoster</c> — répartition Présent/Absent/Sans réponse
/// à partir des Réponses d'un Entraînement, affichée triée par ordre alphabétique (issue tri
/// alphabétique). Pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class TrainingServiceBuildRosterTests
{
    [Fact]
    public void TrieLesPresentsParOrdreAlphabetique()
    {
        // Arrange
        var zoe = Guid.NewGuid();
        var alice = Guid.NewGuid();
        var displayNameByUserId = new Dictionary<Guid, string> { [zoe] = "Zoé", [alice] = "Alice" };
        var responsesByUserId = new Dictionary<Guid, string> { [zoe] = "present", [alice] = "present" };

        // Act
        var roster = TrainingService.BuildRoster([zoe, alice], displayNameByUserId, responsesByUserId);

        // Assert
        Assert.Equal(["Alice", "Zoé"], roster.Present);
    }

    [Fact]
    public void TrieLesAbsentsParOrdreAlphabetique()
    {
        // Arrange
        var zoe = Guid.NewGuid();
        var alice = Guid.NewGuid();
        var displayNameByUserId = new Dictionary<Guid, string> { [zoe] = "Zoé", [alice] = "Alice" };
        var responsesByUserId = new Dictionary<Guid, string> { [zoe] = "absent", [alice] = "absent" };

        // Act
        var roster = TrainingService.BuildRoster([zoe, alice], displayNameByUserId, responsesByUserId);

        // Assert
        Assert.Equal(["Alice", "Zoé"], roster.Absent);
    }

    [Fact]
    public void TrieLesSansReponseParOrdreAlphabetique()
    {
        // Arrange
        var zoe = Guid.NewGuid();
        var alice = Guid.NewGuid();
        var displayNameByUserId = new Dictionary<Guid, string> { [zoe] = "Zoé", [alice] = "Alice" };

        // Act
        var roster = TrainingService.BuildRoster([zoe, alice], displayNameByUserId, new Dictionary<Guid, string>());

        // Assert
        Assert.Equal(["Alice", "Zoé"], roster.Unknown);
    }

    [Fact]
    public void RepartitEntrePresentAbsentEtSansReponseSelonLaReponse()
    {
        // Arrange
        var present = Guid.NewGuid();
        var absent = Guid.NewGuid();
        var sansReponse = Guid.NewGuid();
        var displayNameByUserId = new Dictionary<Guid, string>
        {
            [present] = "Alice",
            [absent] = "Bob",
            [sansReponse] = "Chloé",
        };
        var responsesByUserId = new Dictionary<Guid, string> { [present] = "present", [absent] = "absent" };

        // Act
        var roster = TrainingService.BuildRoster([present, absent, sansReponse], displayNameByUserId, responsesByUserId);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(["Alice"], roster.Present),
            () => Assert.Equal(["Bob"], roster.Absent),
            () => Assert.Equal(["Chloé"], roster.Unknown));
    }
}

using HandballAsb.Web.Models;
using HandballAsb.Web.Trainings;

namespace HandballAsb.Web.Tests.Trainings;

/// <summary>
/// Tests unitaires de <c>TrainingService.GroupResponsesByTraining</c> — pure, aucun accès Supabase,
/// donc testable directement.
/// </summary>
public class TrainingServiceGroupResponsesByTrainingTests
{
    private static ResponseRow Response(Guid trainingId, Guid userId, string value) => new()
    {
        Id = Guid.NewGuid(),
        TrainingId = trainingId,
        UserId = userId,
        Value = value,
    };

    [Fact]
    public void RegroupeLesReponsesParEntrainementPuisParUtilisateur()
    {
        // Arrange
        var training1 = Guid.NewGuid();
        var training2 = Guid.NewGuid();
        var alice = Guid.NewGuid();
        var bob = Guid.NewGuid();

        // Act
        var grouped = TrainingService.GroupResponsesByTraining(
        [
            Response(training1, alice, "present"),
            Response(training1, bob, "absent"),
            Response(training2, alice, "absent"),
        ]);

        // Assert
        Assert.Multiple(
            () => Assert.Equal("present", grouped[training1][alice]),
            () => Assert.Equal("absent", grouped[training1][bob]),
            () => Assert.Equal("absent", grouped[training2][alice]),
            () => Assert.False(grouped[training2].ContainsKey(bob)));
    }
}

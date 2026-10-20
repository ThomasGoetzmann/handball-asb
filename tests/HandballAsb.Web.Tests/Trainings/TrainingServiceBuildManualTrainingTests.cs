using HandballAsb.Web.Models;
using HandballAsb.Web.Trainings;

namespace HandballAsb.Web.Tests.Trainings;

/// <summary>
/// Tests unitaires de <c>TrainingService.BuildManualTraining</c> (Rdv manuel, issue #27) —
/// pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class TrainingServiceBuildManualTrainingTests
{
    [Fact]
    public void ConstruitUnEntrainementSourceManuelle()
    {
        // Arrange
        var teamId = Guid.NewGuid();
        var startsAt = new DateTime(2026, 11, 3, 19, 0, 0, DateTimeKind.Utc);
        var endsAt = new DateTime(2026, 11, 3, 21, 0, 0, DateTimeKind.Utc);

        // Act
        var training = TrainingService.BuildManualTraining(teamId, startsAt, endsAt);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(teamId, training.TeamId),
            () => Assert.Equal(startsAt, training.StartsAt),
            () => Assert.Equal(endsAt, training.EndsAt),
            () => Assert.Equal(TrainingSource.Manual, training.Source),
            () => Assert.False(training.Cancelled));
    }

    [Fact]
    public void FinAvantOuEgaleAuDebutLeveArgumentException()
    {
        // Arrange
        var teamId = Guid.NewGuid();
        var startsAt = new DateTime(2026, 11, 3, 19, 0, 0, DateTimeKind.Utc);
        var endsAt = startsAt;

        // Act / Assert
        Assert.Throws<ArgumentException>(() => TrainingService.BuildManualTraining(teamId, startsAt, endsAt));
    }
}

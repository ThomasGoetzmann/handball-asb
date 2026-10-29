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
        var training = TrainingService.BuildManualTraining(teamId, startsAt, endsAt, null);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(teamId, training.TeamId),
            () => Assert.Equal(startsAt, training.StartsAt),
            () => Assert.Equal(endsAt, training.EndsAt),
            () => Assert.Equal(TrainingSource.Manual, training.Source),
            () => Assert.False(training.Cancelled),
            () => Assert.Null(training.Label));
    }

    [Fact]
    public void LibelleEstRogneEtConserve()
    {
        // Arrange
        var startsAt = new DateTime(2026, 11, 3, 19, 0, 0, DateTimeKind.Utc);

        // Act
        var training = TrainingService.BuildManualTraining(Guid.NewGuid(), startsAt, startsAt.AddHours(2), "  Match interne  ");

        // Assert
        Assert.Equal("Match interne", training.Label);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void LibelleVideOuBlancDevientNul(string? label)
    {
        // Arrange
        var startsAt = new DateTime(2026, 11, 3, 19, 0, 0, DateTimeKind.Utc);

        // Act
        var training = TrainingService.BuildManualTraining(Guid.NewGuid(), startsAt, startsAt.AddHours(2), label);

        // Assert
        Assert.Null(training.Label);
    }

    [Fact]
    public void LibelleDe60CaracteresEstAccepte_61LeveArgumentException()
    {
        // Arrange
        var startsAt = new DateTime(2026, 11, 3, 19, 0, 0, DateTimeKind.Utc);
        var endsAt = startsAt.AddHours(2);

        // Act / Assert
        Assert.Multiple(
            () => Assert.Equal(60, TrainingService.BuildManualTraining(Guid.NewGuid(), startsAt, endsAt, new string('a', 60)).Label!.Length),
            () => Assert.Throws<ArgumentException>(() => TrainingService.BuildManualTraining(Guid.NewGuid(), startsAt, endsAt, new string('a', 61))));
    }

    [Fact]
    public void FinAvantOuEgaleAuDebutLeveArgumentException()
    {
        // Arrange
        var teamId = Guid.NewGuid();
        var startsAt = new DateTime(2026, 11, 3, 19, 0, 0, DateTimeKind.Utc);
        var endsAt = startsAt;

        // Act / Assert
        Assert.Throws<ArgumentException>(() => TrainingService.BuildManualTraining(teamId, startsAt, endsAt, null));
    }
}

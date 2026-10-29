using HandballAsb.Web.Models;
using HandballAsb.Web.Trainings;

namespace HandballAsb.Web.Tests.Trainings;

/// <summary>
/// Tests unitaires de <c>TrainingService.ApplyManualUpdate</c> (modification d'un Rdv manuel,
/// issue #27) — pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class TrainingServiceApplyManualUpdateTests
{
    private static TrainingRow Manual(DateTime startsAt) => new()
    {
        Id = Guid.NewGuid(),
        TeamId = Guid.NewGuid(),
        StartsAt = startsAt,
        EndsAt = startsAt.AddHours(2),
        Source = TrainingSource.Manual,
        Cancelled = false,
    };

    [Fact]
    public void ModifieLesHorairesDUnEntrainementManuel()
    {
        // Arrange
        var training = Manual(new DateTime(2026, 11, 3, 19, 0, 0, DateTimeKind.Utc));
        var newStartsAt = new DateTime(2026, 11, 4, 20, 0, 0, DateTimeKind.Utc);
        var newEndsAt = new DateTime(2026, 11, 4, 22, 0, 0, DateTimeKind.Utc);

        // Act
        var updated = TrainingService.ApplyManualUpdate(training, newStartsAt, newEndsAt, null);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(newStartsAt, updated.StartsAt),
            () => Assert.Equal(newEndsAt, updated.EndsAt));
    }

    [Fact]
    public void EntrainementAutoSlotBasculeEnSourceManuelleApresModification()
    {
        // Arrange : "Modifier" est désormais disponible pour tout Entraînement, pas seulement les
        // manuels (issue #85) — la correction protège la ligne d'une future régénération/re-scrape
        // en la faisant basculer en source=manual.
        var training = Manual(new DateTime(2026, 11, 3, 19, 0, 0, DateTimeKind.Utc));
        training.Source = TrainingSource.AutoSlot;

        // Act
        var updated = TrainingService.ApplyManualUpdate(training, training.StartsAt, training.EndsAt.AddHours(1), null);

        // Assert
        Assert.Equal(TrainingSource.Manual, updated.Source);
    }

    [Fact]
    public void AjouterUnLibelleSeulSurUnAutoSlotLeFigeEnSourceManuelle()
    {
        // Arrange
        var training = Manual(new DateTime(2026, 11, 3, 19, 0, 0, DateTimeKind.Utc));
        training.Source = TrainingSource.AutoSlot;

        // Act
        var updated = TrainingService.ApplyManualUpdate(training, training.StartsAt, training.EndsAt, "Séance vidéo");

        // Assert
        Assert.Multiple(
            () => Assert.Equal("Séance vidéo", updated.Label),
            () => Assert.Equal(TrainingSource.Manual, updated.Source));
    }

    [Fact]
    public void LibelleVideEnModificationSupprimeLeLibelle()
    {
        // Arrange
        var training = Manual(new DateTime(2026, 11, 3, 19, 0, 0, DateTimeKind.Utc));
        training.Label = "Ancien libellé";

        // Act
        var updated = TrainingService.ApplyManualUpdate(training, training.StartsAt, training.EndsAt, "  ");

        // Assert
        Assert.Null(updated.Label);
    }

    [Fact]
    public void FinAvantOuEgaleAuDebutLeveArgumentException()
    {
        // Arrange
        var training = Manual(new DateTime(2026, 11, 3, 19, 0, 0, DateTimeKind.Utc));

        // Act / Assert
        Assert.Throws<ArgumentException>(() => TrainingService.ApplyManualUpdate(training, training.StartsAt, training.StartsAt, null));
    }
}

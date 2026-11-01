using HandballAsb.Web.Models;
using HandballAsb.Web.Trainings;

namespace HandballAsb.Web.Tests.Trainings;

/// <summary>
/// Tests unitaires de <c>TrainingSchedule.PlanCancellation</c> (Entraînements à annuler, issue #11) —
/// pure, aucun accès Supabase, donc testable directement.
///
/// Dates fixées début novembre (heure d'hiver, Paris = UTC+1 sans ambiguïté DST)
/// pour garder les conversions UTC prévisibles.
/// </summary>
public class TrainingSchedulePlanCancellationToCancelTests
{
    // Mardi 3 novembre 2026, 20h00 Paris = 19h00 UTC.
    private static readonly DateTime MardiStartsAtUtc = new(2026, 11, 3, 19, 0, 0);

    private static TrainingRow Materialized(DateTime startsAtUtc, bool cancelled = false) => new()
    {
        Id = Guid.NewGuid(),
        TeamId = Guid.NewGuid(),
        StartsAt = startsAtUtc,
        EndsAt = startsAtUtc.AddHours(2),
        Source = TrainingSource.AutoSlot,
        Cancelled = cancelled,
    };

    [Fact]
    public void MarqueUnEntrainementMaterialiseComprisDansLaPlage()
    {
        // Arrange
        var training = Materialized(MardiStartsAtUtc);

        // Act
        var result = TrainingSchedule.PlanCancellation([], [training], new DateTime(2026, 11, 3), new DateTime(2026, 11, 3)).ToCancel;

        // Assert
        Assert.Same(training, Assert.Single(result));
    }

    [Fact]
    public void IgnoreUnEntrainementMaterialiseHorsDeLaPlage()
    {
        // Arrange
        var training = Materialized(MardiStartsAtUtc);

        // Act
        var result = TrainingSchedule.PlanCancellation([], [training], new DateTime(2026, 11, 4), new DateTime(2026, 11, 5)).ToCancel;

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public void IgnoreUnEntrainementDejaCancelled()
    {
        // Arrange : déjà cancelled=true, pas besoin de le retoucher.
        var training = Materialized(MardiStartsAtUtc, cancelled: true);

        // Act
        var result = TrainingSchedule.PlanCancellation([], [training], new DateTime(2026, 11, 3), new DateTime(2026, 11, 3)).ToCancel;

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public void BornesDeLaPlageInclusives()
    {
        // Arrange : l'Entraînement tombe exactement sur la borne de fin.
        var training = Materialized(MardiStartsAtUtc);

        // Act
        var result = TrainingSchedule.PlanCancellation([], [training], new DateTime(2026, 11, 1), new DateTime(2026, 11, 3)).ToCancel;

        // Assert
        Assert.Same(training, Assert.Single(result));
    }
}

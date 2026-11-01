using HandballAsb.Web.Models;
using HandballAsb.Web.Trainings;

namespace HandballAsb.Web.Tests.Trainings;

/// <summary>
/// Tests unitaires de <c>TrainingSchedule.PlanCancellation</c> (matérialisation d'une
/// annulation, issue #11) — pure, aucun accès Supabase, donc testable directement.
///
/// Dates fixées début novembre (heure d'hiver, Paris = UTC+1 sans ambiguïté DST)
/// pour garder les conversions UTC prévisibles.
/// </summary>
public class TrainingSchedulePlanCancellationToMaterializeTests
{
    // Mardi 3 novembre 2026, 20h00 Paris = 19h00 UTC.
    private static readonly DateTime AMardi = new(2026, 11, 3);

    private static RecurringSlotRow MardiSoir() => new()
    {
        TeamId = Guid.NewGuid(),
        Weekday = (short)DayOfWeek.Tuesday,
        StartTime = new TimeSpan(20, 0, 0),
        EndTime = new TimeSpan(22, 0, 0),
    };

    [Fact]
    public void TrouveUneOccurrenceSurUnePlageDUnJour()
    {
        // Arrange
        var slot = MardiSoir();

        // Act
        var occurrences = TrainingSchedule.PlanCancellation([slot], [], AMardi, AMardi).ToMaterialize;

        // Assert
        var occurrence = Assert.Single(occurrences);
        Assert.Equal(new DateTime(2026, 11, 3, 19, 0, 0), occurrence.StartsAtUtc);
    }

    [Fact]
    public void IgnoreUneOccurrenceHorsDeLaPlage()
    {
        // Arrange
        var slot = MardiSoir();

        // Act : plage qui ne couvre pas le mardi.
        var occurrences = TrainingSchedule.PlanCancellation([slot], [], AMardi.AddDays(1), AMardi.AddDays(2)).ToMaterialize;

        // Assert
        Assert.Empty(occurrences);
    }

    [Fact]
    public void NExcutPasUneOccurrenceDejaCommenceeAuJourMeme()
    {
        // Arrange : contrairement à Occurrences, aucune notion de "maintenant" ici —
        // la plage couvre le mardi entier, peu importe l'heure réelle.
        var slot = MardiSoir();

        // Act
        var occurrences = TrainingSchedule.PlanCancellation([slot], [], AMardi, AMardi).ToMaterialize;

        // Assert
        Assert.Single(occurrences);
    }

    [Fact]
    public void TrouveToutesLesOccurrencesSurUnePeriode()
    {
        // Arrange : deux Créneaux (mardi + jeudi), plage d'une semaine complète.
        var mardi = MardiSoir();
        var jeudi = new RecurringSlotRow
        {
            TeamId = mardi.TeamId,
            Weekday = (short)DayOfWeek.Thursday,
            StartTime = new TimeSpan(20, 0, 0),
            EndTime = new TimeSpan(22, 0, 0),
        };

        // Act
        var occurrences = TrainingSchedule.PlanCancellation([mardi, jeudi], [], AMardi, AMardi.AddDays(6)).ToMaterialize;

        // Assert : mardi 3 et jeudi 5 novembre, rien d'autre.
        Assert.Equal(2, occurrences.Count);
    }

    [Fact]
    public void ConvertitLHeureDeFinDuCreneauEnUtc()
    {
        // Arrange
        var slot = MardiSoir();

        // Act
        var occurrences = TrainingSchedule.PlanCancellation([slot], [], AMardi, AMardi).ToMaterialize;

        // Assert : 22h00 Paris (heure d'hiver) = 21h00 UTC.
        Assert.Equal(new DateTime(2026, 11, 3, 21, 0, 0), Assert.Single(occurrences).EndsAtUtc);
    }

    [Fact]
    public void NeMaterialisePasUneOccurrenceDontLEntrainementExisteDeja()
    {
        // Arrange : le mardi est déjà matérialisé, il passe par ToCancel et non par ToMaterialize.
        var slot = MardiSoir();
        var existing = new TrainingRow
        {
            Id = Guid.NewGuid(),
            TeamId = slot.TeamId,
            StartsAt = new DateTime(2026, 11, 3, 19, 0, 0, DateTimeKind.Utc),
            EndsAt = new DateTime(2026, 11, 3, 21, 0, 0, DateTimeKind.Utc),
            Source = TrainingSource.AutoSlot,
        };

        // Act
        var plan = TrainingSchedule.PlanCancellation([slot], [existing], AMardi, AMardi);

        // Assert
        Assert.Multiple(
            () => Assert.Empty(plan.ToMaterialize),
            () => Assert.Same(existing, Assert.Single(plan.ToCancel)));
    }
}

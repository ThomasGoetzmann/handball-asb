using HandballAsb.Web.Models;
using HandballAsb.Web.Trainings;

namespace HandballAsb.Web.Tests.Trainings;

/// <summary>
/// Tests unitaires de <c>TrainingService.ComputeOccurrences</c> (spec §4 étapes 1 et 3) —
/// pure, aucun accès Supabase, donc testable directement.
///
/// Dates fixées début novembre (heure d'hiver, Paris = UTC+1 sans ambiguïté DST)
/// pour garder les conversions UTC prévisibles.
/// </summary>
public class TrainingServiceComputeOccurrencesTests
{
    // Mardi 3 novembre 2026.
    private static readonly DateTime AMardi = new(2026, 11, 3);

    private static RecurringSlotRow MardiSoir() => new()
    {
        TeamId = Guid.NewGuid(),
        Weekday = (short)DayOfWeek.Tuesday,
        StartTime = new TimeSpan(20, 0, 0),
        EndTime = new TimeSpan(22, 0, 0),
    };

    [Fact]
    public void GenereUneOccurrenceVirtuelleAuBonCreneauUtc()
    {
        // Arrange
        var nowParis = AMardi.AddHours(8);
        var slot = MardiSoir();

        // Act
        var occurrences = TrainingService.ComputeOccurrences(
            [slot], [], [], nowParis, nowParis.Date.AddDays(21));

        // Assert
        var premiere = Assert.Single(occurrences, o => o.StartsAt.Date == AMardi.Date);
        Assert.Multiple(
            () => Assert.Null(premiere.Materialized),
            // 20h00 Paris (heure d'hiver, UTC+1) = 19h00 UTC.
            () => Assert.Equal(new DateTime(2026, 11, 3, 19, 0, 0), premiere.StartsAt),
            () => Assert.Equal(new DateTime(2026, 11, 3, 21, 0, 0), premiere.EndsAt));
    }

    [Fact]
    public void ExclutUneOccurrenceDejaCommencee()
    {
        // Arrange : now situé après l'heure de début du Créneau du jour même.
        var nowParis = AMardi.AddHours(21);
        var slot = MardiSoir();

        // Act
        var occurrences = TrainingService.ComputeOccurrences(
            [slot], [], [], nowParis, nowParis.Date.AddDays(21));

        // Assert
        Assert.DoesNotContain(occurrences, o => o.StartsAt.Date == AMardi.Date);
    }

    [Fact]
    public void FusionneAvecLEntrainementDejaMaterialise()
    {
        // Arrange
        var nowParis = AMardi.AddHours(8);
        var slot = MardiSoir();
        var materialized = new TrainingRow
        {
            Id = Guid.NewGuid(),
            TeamId = slot.TeamId,
            StartsAt = new DateTime(2026, 11, 3, 19, 0, 0),
            EndsAt = new DateTime(2026, 11, 3, 21, 0, 0),
            Source = "auto_slot",
            Cancelled = false,
        };

        // Act
        var occurrences = TrainingService.ComputeOccurrences(
            [slot], [], [materialized], nowParis, nowParis.Date.AddDays(21));

        // Assert
        var premiere = occurrences.Single(o => o.StartsAt == materialized.StartsAt);
        Assert.Same(materialized, premiere.Materialized);
    }

    [Fact]
    public void ExclutUneOccurrenceVirtuelleDansUnePlageAnnulee()
    {
        // Arrange
        var nowParis = AMardi.AddHours(8);
        var slot = MardiSoir();
        var cancellation = new TrainingCancellationRow
        {
            TeamId = slot.TeamId,
            StartDate = AMardi,
            EndDate = AMardi,
            Reason = "Vacances",
        };

        // Act
        var occurrences = TrainingService.ComputeOccurrences(
            [slot], [cancellation], [], nowParis, nowParis.Date.AddDays(21));

        // Assert
        Assert.DoesNotContain(occurrences, o => o.StartsAt.Date == AMardi.Date);
    }

    [Fact]
    public void IncluUnEntrainementManuelSansCreneauCorrespondant()
    {
        // Arrange : un Rdv manuel (issue #27) créé un jour/heure qui ne correspond à aucun
        // Créneau récurrent — sinon il n'apparaîtrait jamais dans la liste (bug constaté en usage
        // réel : la boucle ne parcourait que les Créneaux, jamais les Entraînements matérialisés
        // orphelins).
        var nowParis = AMardi.AddHours(8);
        var slot = MardiSoir();
        var manualTraining = new TrainingRow
        {
            Id = Guid.NewGuid(),
            TeamId = slot.TeamId,
            StartsAt = new DateTime(2026, 11, 5, 18, 0, 0),
            EndsAt = new DateTime(2026, 11, 5, 20, 0, 0),
            Source = "manual",
            Cancelled = false,
        };

        // Act
        var occurrences = TrainingService.ComputeOccurrences(
            [slot], [], [manualTraining], nowParis, nowParis.Date.AddDays(21));

        // Assert
        var occurrence = occurrences.Single(o => o.StartsAt == manualTraining.StartsAt);
        Assert.Same(manualTraining, occurrence.Materialized);
    }

    [Fact]
    public void ExclutUnEntrainementManuelDejaPasse()
    {
        // Arrange : un Rdv manuel dont l'heure de début est déjà passée ne doit plus apparaître
        // (spec CONTEXT.md : "un Entraînement passé est figé et n'est plus affiché"), même règle
        // que pour une occurrence virtuelle.
        var nowParis = AMardi.AddHours(8);
        var slot = MardiSoir();
        var pastManualTraining = new TrainingRow
        {
            Id = Guid.NewGuid(),
            TeamId = slot.TeamId,
            StartsAt = new DateTime(2026, 11, 1, 18, 0, 0),
            EndsAt = new DateTime(2026, 11, 1, 20, 0, 0),
            Source = "manual",
            Cancelled = false,
        };

        // Act
        var occurrences = TrainingService.ComputeOccurrences(
            [slot], [], [pastManualTraining], nowParis, nowParis.Date.AddDays(21));

        // Assert
        Assert.DoesNotContain(occurrences, o => o.StartsAt == pastManualTraining.StartsAt);
    }

    [Fact]
    public void NExcutPasUnEntrainementDejaMaterialiseMemeDansUnePlageAnnulee()
    {
        // Arrange : un Créneau annulé après matérialisation ne doit pas faire disparaître
        // l'Entraînement déjà posé (ex. cancelled=true géré par ailleurs, pas ici).
        var nowParis = AMardi.AddHours(8);
        var slot = MardiSoir();
        var materialized = new TrainingRow
        {
            Id = Guid.NewGuid(),
            TeamId = slot.TeamId,
            StartsAt = new DateTime(2026, 11, 3, 19, 0, 0),
            EndsAt = new DateTime(2026, 11, 3, 21, 0, 0),
            Source = "auto_slot",
            Cancelled = true,
        };
        var cancellation = new TrainingCancellationRow
        {
            TeamId = slot.TeamId,
            StartDate = AMardi,
            EndDate = AMardi,
            Reason = "Vacances",
        };

        // Act
        var occurrences = TrainingService.ComputeOccurrences(
            [slot], [cancellation], [materialized], nowParis, nowParis.Date.AddDays(21));

        // Assert
        var premiere = occurrences.Single(o => o.StartsAt == materialized.StartsAt);
        Assert.Same(materialized, premiere.Materialized);
    }
}

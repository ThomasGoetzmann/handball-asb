using HandballAsb.Web.Models;

namespace HandballAsb.Web.Trainings;

/// <summary>Occurrence d'Entraînement : virtuelle (<see cref="Materialized"/> nul) ou déjà matérialisée.</summary>
public sealed record TrainingOccurrence(DateTime StartsAt, DateTime EndsAt, TrainingRow? Materialized);

/// <summary>Ce qu'une Annulation de période change : à marquer cancelled=true, et à matérialiser déjà annulées.</summary>
public sealed record CancellationPlan(
    IReadOnlyList<TrainingRow> ToCancel,
    IReadOnlyList<(DateTime StartsAtUtc, DateTime EndsAtUtc)> ToMaterialize);

/// <summary>
/// Calendrier des Entraînements (issues #11 et #114) : occurrences, plan d'Annulation et motif
/// affiché. Pur, sans accès Supabase.
/// </summary>
public static class TrainingSchedule
{
    // Motif appliqué quand l'Entraîneur/Admin n'en saisit aucun (spec issue #94) — jamais affiché
    // en suffixe du badge "Annulé" (voir CancellationReason).
    internal const string DefaultCancellationReason = "Entraînement annulé";

    /// <summary>
    /// Occurrences virtuelles des Créneaux récurrents, sans les plages annulées non matérialisées,
    /// fusionnées avec les Entraînements matérialisés de la fenêtre (issue #11).
    /// </summary>
    public static List<TrainingOccurrence> Occurrences(
        IReadOnlyList<RecurringSlotRow> slots,
        IReadOnlyList<TrainingCancellationRow> cancellations,
        IReadOnlyList<TrainingRow> trainings,
        DateTime nowParis,
        DateTime horizonEndDateParis,
        PastRdvVisibilityPreference pastVisibility)
    {
        var materializedByStartsAt = trainings.ToDictionary(t => t.StartsAt);
        var result = new List<TrainingOccurrence>();

        // Bornée à partir d'aujourd'hui : aucune date générée ici n'est antérieure à aujourd'hui,
        // donc jamais masquable par "Cacher les rdv passés" (délai minimal d'un jour, issue #137).
        // Un Créneau du jour déjà commencé reste affiché, "Terminé" une fois son heure de fin passée.
        foreach (var (date, startsAtUtc, endsAtUtc) in SlotOccurrencesInRange(slots, nowParis.Date, horizonEndDateParis))
        {
            if (materializedByStartsAt.TryGetValue(startsAtUtc, out var materialized))
            {
                result.Add(new TrainingOccurrence(startsAtUtc, endsAtUtc, materialized));
                continue;
            }

            // Une plage annulée bloque seulement la génération virtuelle, pas les Entraînements matérialisés.
            if (!cancellations.Any(c => date >= c.StartDate.Date && date <= c.EndDate.Date))
            {
                result.Add(new TrainingOccurrence(startsAtUtc, endsAtUtc, null));
            }
        }

        // Un Rdv manuel (issue #27) ne correspond en général à aucun Créneau : sans ce second
        // passage il serait absent du résultat. Il peut être daté dans le passé,
        // la préférence "Cacher les rdv passés" s'applique donc ici (issue #137).
        var includedStartsAt = result.Select(o => o.StartsAt).ToHashSet();
        foreach (var training in trainings)
        {
            if (includedStartsAt.Contains(training.StartsAt))
            {
                continue;
            }

            var startsAtParis = ParisCalendar.FromUtc(training.StartsAt);
            if (RdvVisibility.IsHidden(startsAtParis.Date, nowParis.Date, pastVisibility) || startsAtParis.Date > horizonEndDateParis)
            {
                continue;
            }

            result.Add(new TrainingOccurrence(training.StartsAt, training.EndsAt, training));
        }

        return result;
    }

    /// <summary>
    /// Annulation de la plage de dates (bornes incluses, issue #11) : les Entraînements matérialisés
    /// non annulés qui y tombent, et les occurrences de Créneau encore virtuelles à matérialiser
    /// déjà annulées. Sans notion de « maintenant » : la plage est couverte en entier.
    /// </summary>
    public static CancellationPlan PlanCancellation(
        IReadOnlyList<RecurringSlotRow> slots, IReadOnlyList<TrainingRow> trainings, DateTime startDate, DateTime endDate)
    {
        var toCancel = trainings
            .Where(t => !t.Cancelled)
            .Where(t =>
            {
                var startsAtDateParis = ParisCalendar.DateOf(t.StartsAt);
                return startsAtDateParis >= startDate.Date && startsAtDateParis <= endDate.Date;
            })
            .ToList();

        var materializedStartsAt = trainings.Select(t => t.StartsAt).ToHashSet();
        var toMaterialize = SlotOccurrencesInRange(slots, startDate, endDate)
            .Where(o => !materializedStartsAt.Contains(o.StartsAtUtc))
            .Select(o => (o.StartsAtUtc, o.EndsAtUtc))
            .ToList();

        return new CancellationPlan(toCancel, toMaterialize);
    }

    /// <summary>
    /// Motif d'Annulation à afficher pour une occurrence annulée à cette date (spec issue #114),
    /// parmi les Annulations déjà chargées de l'Équipe.
    /// </summary>
    public static string? CancellationReason(
        IReadOnlyList<TrainingCancellationRow> cancellations, DateTime startsAtDateParis)
    {
        var mostRecent = cancellations
            .Where(c => startsAtDateParis >= c.StartDate.Date && startsAtDateParis <= c.EndDate.Date)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefault();
        if (mostRecent is null)
        {
            return null;
        }

        return mostRecent.Reason == DefaultCancellationReason ? null : mostRecent.Reason;
    }

    // Date × Créneau de la plage (bornes incluses), heures converties de Paris en UTC.
    private static IEnumerable<(DateTime Date, DateTime StartsAtUtc, DateTime EndsAtUtc)> SlotOccurrencesInRange(
        IReadOnlyList<RecurringSlotRow> slots, DateTime startDate, DateTime endDate)
    {
        for (var date = startDate.Date; date <= endDate.Date; date = date.AddDays(1))
        {
            foreach (var slot in slots.Where(s => s.Weekday == (int)date.DayOfWeek))
            {
                yield return (date, ParisCalendar.ToUtc(date + slot.StartTime), ParisCalendar.ToUtc(date + slot.EndTime));
            }
        }
    }
}

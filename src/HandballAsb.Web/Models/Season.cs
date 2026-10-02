using System.Globalization;

namespace HandballAsb.Web.Models;

/// <summary>
/// Saison (CONTEXT.md § Saison) : pivot au 1er juillet, dérivé par calcul, sans colonne dédiée.
/// Point de calcul unique — voir la note de consolidation de l'issue #117 : le premier des
/// tickets #117/#121 à l'implémenter l'extrait ici, l'autre le réutilise plutôt que de
/// recalculer le pivot séparément.
/// </summary>
public static class Season
{
    /// <summary>Date de début (1er juillet) de la Saison contenant <paramref name="at"/>.</summary>
    public static DateTime StartDateFor(DateTime at)
    {
        var year = at.Month >= 7 ? at.Year : at.Year - 1;
        return new DateTime(year, 7, 1, 0, 0, 0, DateTimeKind.Utc);
    }

    /// <summary>
    /// Une Saison est entièrement écoulée dès que le 1er juillet suivant sa fin est franchi
    /// (CONTEXT.md § Anonymisation) — jamais la Saison en cours.
    /// </summary>
    public static bool IsFullyElapsed(DateTime seasonStartDate, DateTime now) =>
        StartDateFor(now) > seasonStartDate;

    /// <summary>
    /// Mois de départ proposés par le filtre Statistiques (CONTEXT.md § Taux de présence) :
    /// du 1er septembre au mois en cours inclus de la Saison contenant <paramref name="now"/>.
    /// </summary>
    public static IReadOnlyList<DateTime> AvailableStatsStartMonths(DateTime now)
    {
        var currentMonth = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var months = new List<DateTime>();
        for (var month = new DateTime(StartDateFor(now).Year, 9, 1, 0, 0, 0, DateTimeKind.Utc);
             month <= currentMonth;
             month = month.AddMonths(1))
        {
            months.Add(month);
        }

        return months;
    }

    /// <summary>
    /// Mois de départ à appliquer au filtre Statistiques ; <c>null</c> = « Début de saison ».
    /// </summary>
    public static DateTime? ResolveStatsStartMonth(string? stored, DateTime now)
    {
        if (stored == string.Empty)
        {
            return null;
        }

        var available = AvailableStatsStartMonths(now);
        var storedMonth = available.Cast<DateTime?>().FirstOrDefault(m => m!.Value.ToString("yyyy-MM", CultureInfo.InvariantCulture) == stored);
        return storedMonth ?? available.Cast<DateTime?>().FirstOrDefault();
    }
}

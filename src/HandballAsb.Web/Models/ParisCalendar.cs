using System.Globalization;

namespace HandballAsb.Web.Models;

/// <summary>
/// Calendrier du Club, à l'heure de Paris (issue #11) : les dates sont stockées en UTC mais
/// affichées, saisies et regroupées en jours/weekends parisiens, indépendamment du fuseau du
/// navigateur. Point de calcul unique pour la conversion de fuseau, le format français des dates et
/// la notion de weekend (CONTEXT.md § Double sélection).
/// </summary>
public static class ParisCalendar
{
    public static readonly TimeZoneInfo TimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    public static DateTime FromUtc(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(utc, TimeZone);

    /// <summary>Jour calendaire parisien (minuit) d'un instant UTC.</summary>
    public static DateTime DateOf(DateTime utc) => FromUtc(utc).Date;

    public static DateTime ToUtc(DateTime parisLocal) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(parisLocal, DateTimeKind.Unspecified), TimeZone);

    /// <summary>Jour complet, ex. « Samedi 26 Septembre ». Reçoit une date déjà à l'heure de Paris.</summary>
    public static string FormatDay(DateTime parisLocal)
    {
        var dayName = French.TextInfo.ToTitleCase(parisLocal.ToString("dddd", French));
        var monthName = French.TextInfo.ToTitleCase(parisLocal.ToString("MMMM", French));
        return $"{dayName} {parisLocal.Day} {monthName}";
    }

    /// <summary>Jour abrégé, ex. « sam. 12 ». Reçoit une date déjà à l'heure de Paris.</summary>
    public static string FormatShortDay(DateTime parisLocal) => $"{parisLocal.ToString("ddd", French)} {parisLocal.Day}";

    /// <summary>Heure, ex. « 20h00 ». Reçoit une date déjà à l'heure de Paris.</summary>
    public static string FormatTime(DateTime parisLocal) => $"{parisLocal:HH}h{parisLocal:mm}";

    /// <summary>
    /// Fenêtre de dates, ex. « 18-20 sept. » ou « 30 sept.-2 oct. » — mois abrégé en minuscules avec
    /// point (fr-FR), contrairement au mois complet de <see cref="FormatDay"/>.
    /// </summary>
    public static string FormatWindow(DateTime start, DateTime end) =>
        start.Month == end.Month
            ? $"{start.Day}-{end.Day} {start.ToString("MMM", French)}"
            : $"{start.Day} {start.ToString("MMM", French)}-{end.Day} {end.ToString("MMM", French)}";

    /// <summary>
    /// Dimanche du weekend (vendredi, samedi ou dimanche d'une même semaine civile) contenant ce
    /// jour parisien ; nul en semaine (lundi-jeudi), qui n'appartient à aucun weekend.
    /// </summary>
    public static DateTime? WeekendOf(DateTime parisDate) => parisDate.DayOfWeek switch
    {
        DayOfWeek.Friday => parisDate.Date.AddDays(2),
        DayOfWeek.Saturday => parisDate.Date.AddDays(1),
        DayOfWeek.Sunday => parisDate.Date,
        _ => null,
    };

    /// <summary>Deux instants UTC tombent-ils sur le même weekend parisien (jour entier, sans distinction d'heure) ?</summary>
    public static bool IsSameWeekend(DateTime utcA, DateTime utcB)
    {
        var weekendA = WeekendOf(DateOf(utcA));
        return weekendA is not null && weekendA == WeekendOf(DateOf(utcB));
    }
}

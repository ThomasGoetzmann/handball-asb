using System.Globalization;
using HandballAsb.Web.Calendrier;
using HandballAsb.Web.Trainings;

namespace HandballAsb.Web.Prototypes.Issue194Calendrier;

// PROTOTYPE issue #194 (jetable) — duplique le formatage privé de Calendrier.razor
// (FormatDayHeader/FormatRow/FormatTime) pour ne pas toucher au code réel pendant la comparaison
// des variantes. À supprimer avec le reste de ce dossier une fois une variante retenue.
internal static class Formatting
{
    public static string SectionHeader(CalendrierSection section) => section.Kind switch
    {
        CalendrierSectionKind.Day => DayHeader(section.Date!.Value),
        CalendrierSectionKind.JourAConfirmer => "Jour à confirmer",
        CalendrierSectionKind.AConfirmer => "À confirmer",
        _ => throw new ArgumentOutOfRangeException(nameof(section), section.Kind, "Section inconnue."),
    };

    public static string DayHeader(DateTime date)
    {
        var culture = CultureInfo.GetCultureInfo("fr-FR");
        var dayName = culture.TextInfo.ToTitleCase(date.ToString("dddd", culture));
        var monthName = culture.TextInfo.ToTitleCase(date.ToString("MMMM", culture));
        return $"{dayName} {date.Day} {monthName}";
    }

    // Format court pour une pastille jour (Variante C), ex. "SAM 27".
    public static string ShortDayLabel(DateTime date)
    {
        var culture = CultureInfo.GetCultureInfo("fr-FR");
        var dayAbbrev = date.ToString("ddd", culture).TrimEnd('.').ToUpperInvariant();
        return $"{dayAbbrev} {date.Day}";
    }

    public static string RowText(CalendrierSectionKind kind, CalendrierMatchRow match) =>
        kind == CalendrierSectionKind.Day
            ? $"{Time(match.StartsAt!.Value)} : {CalendrierService.FormatMatchup(match)}"
            : $"Heure à confirmer : {CalendrierService.FormatMatchup(match)}";

    // "Heure : " ou "Heure à confirmer : " seul, sans le "[Équipe-Compétition] vs Adversaire" —
    // pour les Variantes E/F qui reconstruisent ce dernier avec un balisage dédié (badge ou emphase).
    public static string TimePrefix(CalendrierSectionKind kind, CalendrierMatchRow match) =>
        kind == CalendrierSectionKind.Day ? $"{Time(match.StartsAt!.Value)} : " : "Heure à confirmer : ";

    // Même ordre Domicile/Extérieur que CalendrierService.FormatMatchup (Équipe du Club à gauche
    // par défaut si indéterminé), mais en morceaux distincts pour les Variantes E/F.
    public static MatchupDisplay Matchup(CalendrierMatchRow match) => new(
        $"{match.TeamName}-{match.CompetitionLabel}",
        match.Opponent ?? "Adversaire à confirmer",
        ClubFirst: match.IsHome != false);

    private static string Time(DateTime startsAt)
    {
        var startsAtParis = TimeZoneInfo.ConvertTimeFromUtc(startsAt, TrainingService.ParisTimeZone);
        return $"{startsAtParis:HH}h{startsAtParis:mm}";
    }
}

// PROTOTYPE issue #194 (jetable) — voir Formatting.Matchup. ClubFirst reprend l'ordre
// Domicile/Extérieur de CalendrierService.FormatMatchup (Équipe du Club à gauche par défaut).
internal readonly record struct MatchupDisplay(string ClubLabel, string Opponent, bool ClubFirst);

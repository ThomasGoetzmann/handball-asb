using System.Globalization;
using HandballAsb.Web.Models;
using HandballAsb.Web.Trainings;

namespace HandballAsb.Web.Calendrier;

/// <summary>
/// Écran Calendrier (issue #190) : liste en lecture seule de tous les Matchs à venir du Club, toutes
/// Équipes/Compétitions confondues — accessible à tout Utilisateur authentifié, y compris sans
/// Adhésion (RLS ouverte sur match/competition/team, voir migration dédiée).
/// </summary>
public sealed class CalendrierService
{
    private readonly Supabase.Client _client;

    public CalendrierService(Supabase.Client client) => _client = client;

    /// <summary>
    /// Sections affichées par l'écran Calendrier (issue #190) : toutes les Équipes/Compétitions du
    /// Club, jamais filtrées à celles de l'Utilisateur courant (contrairement à
    /// <see cref="Matches.MatchService.LoadUpcomingAsync"/>) — la nouvelle policy RLS d'ouverture à
    /// tout `authenticated` rend cette table entière lisible.
    /// </summary>
    public async Task<IReadOnlyList<CalendrierSection>> LoadUpcomingSectionsAsync()
    {
        var matchesTask = _client.From<MatchRow>().Get();
        var teamsTask = _client.From<TeamRow>().Get();
        var competitionsTask = _client.From<CompetitionRow>().Get();
        await Task.WhenAll(matchesTask, teamsTask, competitionsTask);

        var teamNameById = teamsTask.Result.Models.ToDictionary(t => t.Id, t => t.Name);
        var competitionLabelById = competitionsTask.Result.Models.ToDictionary(c => c.Id, c => c.Label);

        var rows = matchesTask.Result.Models
            .Select(m => new CalendrierMatchRow(
                m.Id,
                m.StartsAt is { } startsAt ? startsAt.FixPostgrestTimestamptz() : null,
                m.EstimatedWindowStart,
                m.EstimatedWindowEnd,
                teamNameById.GetValueOrDefault(m.TeamId, "?"),
                competitionLabelById.GetValueOrDefault(m.CompetitionId, "?"),
                m.Opponent,
                m.IsHome,
                m.Cancelled))
            .ToList();

        return BuildSections(rows, DateTime.UtcNow);
    }

    /// <summary>
    /// Tri des Matchs multiples d'une sous-section "Jour à confirmer"/"À confirmer" (issue #190) :
    /// par Équipe puis Compétition. Pure — testée directement en unitaire.
    /// </summary>
    internal static List<CalendrierMatchRow> SortByTeamThenCompetition(IEnumerable<CalendrierMatchRow> matches) =>
        matches
            .OrderBy(m => m.TeamName, StringComparer.Ordinal)
            .ThenBy(m => m.CompetitionLabel, StringComparer.Ordinal)
            .ToList();

    /// <summary>
    /// Équivalent texte du rendu HTML de <see cref="Components.Calendrier.MatchupLine"/> (issue
    /// #199), pour le texte copié dans le presse-papier — même ordre Club/Adversaire porté par
    /// <see cref="MatchupParts.ClubFirst"/>. Pure — testée directement en unitaire.
    /// </summary>
    internal static string FormatMatchupLine(MatchupParts parts) => parts.ClubFirst
        ? $"{parts.ClubLabel} vs {parts.Opponent}"
        : $"{parts.Opponent} vs {parts.ClubLabel}";

    /// <summary>
    /// En-tête d'une <see cref="CalendrierSection"/> (issue #190), déplacé depuis Calendrier.razor
    /// (issue #199) pour être réutilisable par <see cref="BuildBlockCopyText"/>. Pure — testée
    /// indirectement via BuildBlockCopyText.
    /// </summary>
    internal static string SectionHeader(CalendrierSection section) => section.Kind switch
    {
        CalendrierSectionKind.Day => FormatDayHeader(section.Date!.Value),
        CalendrierSectionKind.JourAConfirmer => "Jour à confirmer",
        CalendrierSectionKind.AConfirmer => "À confirmer",
        _ => throw new ArgumentOutOfRangeException(nameof(section), section.Kind, "Section inconnue."),
    };

    // Même format que MatchCard.FormatDate ("Samedi 26 Septembre") — le jour calendaire d'une
    // section Day est déjà résolu à l'heure de Paris par BuildSections. Déplacé depuis
    // Calendrier.razor (issue #199).
    internal static string FormatDayHeader(DateTime date)
    {
        var culture = CultureInfo.GetCultureInfo("fr-FR");
        var dayName = culture.TextInfo.ToTitleCase(date.ToString("dddd", culture));
        var monthName = culture.TextInfo.ToTitleCase(date.ToString("MMMM", culture));
        return $"{dayName} {date.Day} {monthName}";
    }

    // "Heure : " pour un jour exact (issue #190) ; "Heure à confirmer : " pour les deux
    // sous-sections sans heure connue (Jour à confirmer/À confirmer). Déplacé depuis
    // Calendrier.razor (issue #199).
    internal static string TimePrefix(CalendrierSectionKind kind, CalendrierMatchRow match) =>
        kind == CalendrierSectionKind.Day ? $"{FormatTime(match.StartsAt!.Value)} : " : "Heure à confirmer : ";

    private static string FormatTime(DateTime startsAt)
    {
        var startsAtParis = TimeZoneInfo.ConvertTimeFromUtc(startsAt, TrainingService.ParisTimeZone);
        return $"{startsAtParis:HH}h{startsAtParis:mm}";
    }

    /// <summary>
    /// Texte d'un cadre Weekend/SoloDay pour l'icône de copie (issue #199) : reprend le format
    /// écran (en-tête de jour, préfixe heure, ligne matchup), un jour par ligne d'en-tête suivie de
    /// ses Matchs. Pure — testée directement en unitaire.
    /// </summary>
    internal static string BuildBlockCopyText(CalendrierBlock block)
    {
        var sectionTexts = block.Sections.Select(section => string.Join('\n',
        [
            SectionHeader(section),
            .. section.Matches.Select(match => $"{TimePrefix(section.Kind, match)}{FormatMatchupLine(BuildMatchupParts(match))}"),
        ]));

        return string.Join("\n\n", sectionTexts);
    }

    /// <summary>
    /// Un Match décomposé en "[Équipe-Compétition]" / "Adversaire" (issue #190), dans l'ordre
    /// Domicile/Extérieur — l'Équipe du Club en premier par défaut si indéterminé (<c>IsHome</c>
    /// null). Le préfixe Équipe est omis quand la Compétition le répète déjà (issue #197, ex.
    /// Équipe "SM"/Compétition "SM1" → "SM1" seul, pas "SM-SM1") pour éviter la redondance visuelle.
    /// Pure — testée directement en unitaire.
    /// </summary>
    internal static MatchupParts BuildMatchupParts(CalendrierMatchRow match) => new(
        match.CompetitionLabel.StartsWith(match.TeamName, StringComparison.Ordinal)
            ? match.CompetitionLabel
            : $"{match.TeamName}-{match.CompetitionLabel}",
        match.Opponent ?? "Adversaire à confirmer",
        ClubFirst: match.IsHome != false);

    /// <summary>
    /// Regroupe les Matchs à venir en sections ordonnées chronologiquement (issue #190) : une
    /// section <see cref="CalendrierSectionKind.Day"/> par jour calendaire exact (en-tête "Samedi 26
    /// septembre" côté écran, chaque jour de semaine gardant sa propre section à sa place). Pure —
    /// testée directement en unitaire.
    /// </summary>
    internal static IReadOnlyList<CalendrierSection> BuildSections(IReadOnlyList<CalendrierMatchRow> matches, DateTime now)
    {
        var upcoming = matches
            .Where(m => !m.Cancelled && !(m.StartsAt is { } startsAt && RdvVisibility.IsPast(startsAt, now)))
            .ToList();

        var dated = upcoming.Where(m => m.StartsAt is not null);
        var estimatedOnly = upcoming.Where(m => m.StartsAt is null && m.EstimatedWindowStart is not null);
        var undated = upcoming.Where(m => m.StartsAt is null && m.EstimatedWindowStart is null).ToList();

        // Ordre (Date, TypeOrder) : à date égale (dimanche d'un weekend estimé), le "Jour à
        // confirmer" (TypeOrder 1) passe après le jour réel de ce même dimanche (TypeOrder 0),
        // donc bien "en fin de son weekend estimé" (issue #190).
        var daySections = dated
            .GroupBy(m => ToParisDate(m.StartsAt!.Value))
            .Select(g => (Date: g.Key, TypeOrder: 0, Section: new CalendrierSection(CalendrierSectionKind.Day, g.Key, g.OrderBy(m => m.StartsAt).ToList())));

        var jourAConfirmerSections = estimatedOnly
            .GroupBy(m => WeekendEndAnchor(m.EstimatedWindowStart!.Value.Date))
            .Select(g => (Date: g.Key, TypeOrder: 1, Section: new CalendrierSection(CalendrierSectionKind.JourAConfirmer, g.Key, SortByTeamThenCompetition(g))));

        var sections = daySections.Concat(jourAConfirmerSections)
            .OrderBy(s => s.Date)
            .ThenBy(s => s.TypeOrder)
            .Select(s => s.Section)
            .ToList();

        if (undated.Count > 0)
        {
            sections.Add(new CalendrierSection(CalendrierSectionKind.AConfirmer, null, SortByTeamThenCompetition(undated)));
        }

        return sections;
    }

    // Dernier jour (dimanche) du weekend vendredi/samedi/dimanche estimé par la Journée FFHB
    // (CONTEXT.md § Journée) — place la sous-section "Jour à confirmer" en fin de ce weekend. Un
    // jour de semaine (lundi-jeudi, cas non prévu par la FFHB pour une Journée) reste sa propre
    // clé, sans notion de weekend à étendre.
    private static DateTime WeekendEndAnchor(DateTime date) => date.DayOfWeek switch
    {
        DayOfWeek.Friday => date.AddDays(2),
        DayOfWeek.Saturday => date.AddDays(1),
        _ => date,
    };

    /// <summary>
    /// Regroupe les <see cref="CalendrierSection"/> déjà construites par <see cref="BuildSections"/>
    /// en <see cref="CalendrierBlock"/> par weekend (issue #194) : les jours Vendredi/Samedi/Dimanche
    /// d'un même weekend civil partagent un bloc <see cref="CalendrierBlockKind.Weekend"/>, avec
    /// l'éventuel "Jour à confirmer" de ce même weekend estimé (son <see cref="CalendrierSection.Date"/>
    /// porte déjà cette ancre, voir <see cref="BuildSections"/>). Un jour de semaine isolé reste
    /// <see cref="CalendrierBlockKind.SoloDay"/> ; "À confirmer" reste seul, en
    /// <see cref="CalendrierBlockKind.Tail"/>, toujours en dernier. Pure — testée directement en
    /// unitaire.
    /// </summary>
    internal static IReadOnlyList<CalendrierBlock> GroupIntoBlocks(IReadOnlyList<CalendrierSection> sections)
    {
        var blocks = new List<CalendrierBlock>();
        List<CalendrierSection>? current = null;
        DateTime? currentAnchor = null;

        foreach (var section in sections)
        {
            if (section.Kind == CalendrierSectionKind.AConfirmer)
            {
                FlushCurrent();
                blocks.Add(new CalendrierBlock(CalendrierBlockKind.Tail, [section]));
                continue;
            }

            var anchor = WeekendAnchor(section);
            if (anchor is not null && currentAnchor == anchor)
            {
                current!.Add(section);
                continue;
            }

            FlushCurrent();
            if (anchor is not null)
            {
                current = [section];
                currentAnchor = anchor;
            }
            else
            {
                blocks.Add(new CalendrierBlock(CalendrierBlockKind.SoloDay, [section]));
            }
        }

        FlushCurrent();
        return blocks;

        void FlushCurrent()
        {
            if (current is not null)
            {
                blocks.Add(new CalendrierBlock(CalendrierBlockKind.Weekend, current));
            }

            current = null;
            currentAnchor = null;
        }
    }

    // Ancre du weekend (son dimanche, voir WeekendEndAnchor) pour un jour Vendredi/Samedi/Dimanche ou
    // pour "Jour à confirmer" (dont le Date porte déjà cette ancre, voir BuildSections) ; null pour
    // un jour de semaine, jamais rattaché à un weekend.
    private static DateTime? WeekendAnchor(CalendrierSection section) => section.Kind switch
    {
        CalendrierSectionKind.Day when section.Date!.Value.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday or DayOfWeek.Sunday
            => WeekendEndAnchor(section.Date.Value),
        CalendrierSectionKind.JourAConfirmer => section.Date,
        _ => null,
    };

    // Un Match daté est stocké en UTC (timestamptz) ; son jour calendaire d'affichage se lit à
    // l'heure de Paris (même convention que MatchCard.FormatDate).
    private static DateTime ToParisDate(DateTime startsAt) =>
        TimeZoneInfo.ConvertTimeFromUtc(startsAt, TrainingService.ParisTimeZone).Date;
}

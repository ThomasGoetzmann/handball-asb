using HandballAsb.Web.Calendrier;

namespace HandballAsb.Web.Prototypes.Issue194Calendrier;

// PROTOTYPE issue #194 (jetable) — à supprimer avec le reste de ce dossier une fois une variante
// retenue et repliquée proprement. Regroupe les sections déjà construites par
// CalendrierService.BuildSections en blocs Weekend/SoloDay/Tail pour comparer des rendus visuels,
// sans toucher au code réel. Duplique volontairement WeekendEndAnchor (privée dans
// CalendrierService) : ce dossier entier disparaît sans laisser de dépendance derrière lui.
internal static class WeekendGrouping
{
    public enum BlockKind
    {
        // Jours consécutifs (Vendredi/Samedi/Dimanche) d'un même weekend civil, plus l'éventuelle
        // sous-section "Jour à confirmer" rattachée à ce même weekend estimé.
        Weekend,

        // Jour de semaine isolé (Lundi-Jeudi) : jamais regroupé, pas de notion de weekend.
        SoloDay,

        // Sous-section globale "À confirmer" (aucune date, aucun weekend) — toujours en dernier,
        // volontairement hors hiérarchie weekend/jour (issue #194).
        Tail,
    }

    public sealed record Block(BlockKind Kind, IReadOnlyList<CalendrierSection> Sections);

    public static IReadOnlyList<Block> Group(IReadOnlyList<CalendrierSection> sections)
    {
        var blocks = new List<Block>();
        List<CalendrierSection>? current = null;
        DateTime? currentAnchor = null;

        foreach (var section in sections)
        {
            if (section.Kind == CalendrierSectionKind.AConfirmer)
            {
                FlushCurrent();
                blocks.Add(new Block(BlockKind.Tail, new[] { section }));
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
                current = new List<CalendrierSection> { section };
                currentAnchor = anchor;
            }
            else
            {
                blocks.Add(new Block(BlockKind.SoloDay, new[] { section }));
            }
        }

        FlushCurrent();
        return blocks;

        void FlushCurrent()
        {
            if (current is not null)
            {
                blocks.Add(new Block(BlockKind.Weekend, current));
            }

            current = null;
            currentAnchor = null;
        }
    }

    // Ancre du weekend (son dimanche) pour un jour Vendredi/Samedi/Dimanche ou pour "Jour à
    // confirmer" (dont le Date porte déjà cette ancre, voir CalendrierService.BuildSections) ; null
    // pour un jour de semaine, jamais rattaché à un weekend.
    private static DateTime? WeekendAnchor(CalendrierSection section) => section.Kind switch
    {
        CalendrierSectionKind.Day when section.Date!.Value.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday or DayOfWeek.Sunday
            => WeekendEndAnchor(section.Date.Value),
        CalendrierSectionKind.JourAConfirmer => section.Date,
        _ => null,
    };

    private static DateTime WeekendEndAnchor(DateTime date) => date.DayOfWeek switch
    {
        DayOfWeek.Friday => date.AddDays(2),
        DayOfWeek.Saturday => date.AddDays(1),
        _ => date,
    };
}

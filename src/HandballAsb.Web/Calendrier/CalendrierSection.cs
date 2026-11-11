namespace HandballAsb.Web.Calendrier;

/// <summary>
/// Une section de l'écran Calendrier (issue #190), déjà ordonnée à sa place chronologique par
/// <see cref="CalendrierService.BuildSections"/>.
/// </summary>
public closed record CalendrierSection(IReadOnlyList<CalendrierMatchRow> Matches)
{
    /// <summary>Un jour exact daté (en-tête "Samedi 26 septembre").</summary>
    public sealed record Day(DateTime Date, IReadOnlyList<CalendrierMatchRow> Matches) : CalendrierSection(Matches);

    /// <summary>
    /// Matchs à fenêtre estimée seule (Journée FFHB), en fin de leur weekend estimé.
    /// <see cref="WeekendAnchor"/> est le dimanche de ce weekend : repère de tri, jamais affiché.
    /// </summary>
    public sealed record JourAConfirmer(DateTime WeekendAnchor, IReadOnlyList<CalendrierMatchRow> Matches) : CalendrierSection(Matches);

    /// <summary>Section globale des Matchs sans aucune date, tout en bas de la liste.</summary>
    public sealed record AConfirmer(IReadOnlyList<CalendrierMatchRow> Matches) : CalendrierSection(Matches);
}

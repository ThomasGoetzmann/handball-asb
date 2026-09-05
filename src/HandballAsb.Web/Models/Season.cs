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
}

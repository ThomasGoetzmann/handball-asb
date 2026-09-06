namespace HandballAsb.Web.Models;

/// <summary>
/// Règle « un Rdv passé n'est plus affiché » (CONTEXT.md § Rdv), commune à l'Entraînement et au
/// Match (issue #136) — point de calcul unique, pour que les deux implémentations ne divergent
/// pas quand cette condition simple deviendra plusieurs seuils configurables (ticket suivant).
/// </summary>
public static class RdvVisibility
{
    /// <summary>Ce Rdv, de date/heure de début <paramref name="startsAt"/>, est-il déjà passé à l'instant <paramref name="now"/> ?</summary>
    public static bool IsPast(DateTime startsAt, DateTime now) => startsAt <= now;
}

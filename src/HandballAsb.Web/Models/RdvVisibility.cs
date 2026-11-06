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

    /// <summary>Durée approximative d'un Match (un Match n'a pas d'heure de fin), pour l'état « En cours ».</summary>
    public static readonly TimeSpan MatchApproximateDuration = TimeSpan.FromHours(2);

    /// <summary>Ce Match, de début <paramref name="startsAt"/>, est-il commencé depuis moins de <see cref="MatchApproximateDuration"/> à l'instant <paramref name="now"/> ?</summary>
    public static bool IsMatchInProgress(DateTime startsAt, DateTime now) => startsAt <= now && now < startsAt + MatchApproximateDuration;

    /// <summary>
    /// Ce Rdv, de date calendaire <paramref name="rdvDate"/>, doit-il disparaître des listes
    /// Match/Entraînement à la date calendaire <paramref name="today"/>, selon le réglage
    /// « Cacher les rdv passés » (Préférences ⚙, issue #137) ? Comparaison sur la seule partie date
    /// (minuit), sans tenir compte de l'heure — distinct de <see cref="IsPast"/>, qui sert à l'état
    /// « Terminé » (heure de fin/début réelle).
    /// </summary>
    public static bool IsHidden(DateTime rdvDate, DateTime today, PastRdvVisibilityPreference preference)
    {
        // switch exhaustif plutôt qu'un ternaire : une valeur d'enum ajoutée plus tard sans être
        // traitée ici doit planter fort, pas retomber silencieusement sur un autre délai.
        int? hideDelayDays = preference switch
        {
            PastRdvVisibilityPreference.NextDay => 1,
            PastRdvVisibilityPreference.OneDayLater => 2,
            PastRdvVisibilityPreference.OneWeekLater => 7,
            PastRdvVisibilityPreference.OneMonthLater => 30,
            PastRdvVisibilityPreference.Never => null,
            _ => throw new ArgumentOutOfRangeException(nameof(preference), preference, "Préférence inconnue."),
        };

        return hideDelayDays is { } days && rdvDate.Date.AddDays(days) <= today.Date;
    }
}

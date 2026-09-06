namespace HandballAsb.Web.Models;

/// <summary>
/// Réglage « Cacher les rdv passés » (Préférences ⚙, issue #137) : nombre de jours calendaires
/// après la date du Rdv avant qu'il ne disparaisse des listes Match/Entraînement. Commun aux deux
/// types de Rdv, comme <see cref="RdvVisibility"/>.
/// </summary>
public enum PastRdvVisibilityPreference
{
    /// <summary>Dès le lendemain (J+1) — valeur par défaut.</summary>
    NextDay,

    /// <summary>Après 1 jour (J+2).</summary>
    OneDayLater,

    /// <summary>Après une semaine (J+7).</summary>
    OneWeekLater,

    /// <summary>Après un mois (J+30).</summary>
    OneMonthLater,

    /// <summary>Jamais masqué.</summary>
    Never,
}

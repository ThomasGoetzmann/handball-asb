namespace HandballAsb.Web.Calendrier;

/// <summary>
/// Un groupe de <see cref="CalendrierSection"/> tel qu'affiché sur l'écran Calendrier (issue #194),
/// déjà ordonné par <see cref="CalendrierService.GroupIntoBlocks"/>.
/// </summary>
public closed record CalendrierBlock
{
    /// <summary>
    /// Jours Vendredi/Samedi/Dimanche consécutifs d'un même weekend civil,
    /// plus l'éventuel "Jour à confirmer" rattaché à ce même weekend estimé.
    /// Peut ne contenir qu'une seule section : un jour de weekend isolé reste "weekend".
    /// </summary>
    public sealed record Weekend(IReadOnlyList<CalendrierSection> Sections) : CalendrierBlock;

    /// <summary>Un jour de semaine isolé (Lundi-Jeudi), jamais rattaché à un weekend.</summary>
    public sealed record SoloDay(CalendrierSection.Day Section) : CalendrierBlock;

    /// <summary>La section globale "À confirmer", toujours seule et en dernier, hors hiérarchie weekend/jour.</summary>
    public sealed record Tail(CalendrierSection.AConfirmer Section) : CalendrierBlock;
}

namespace HandballAsb.Web.Calendrier;

/// <summary>
/// Regroupement visuel des <see cref="CalendrierSection"/> par weekend (issue #194) :
/// <see cref="Weekend"/> pour les jours Vendredi/Samedi/Dimanche consécutifs d'un même weekend
/// civil (plus l'éventuelle sous-section <see cref="CalendrierSectionKind.JourAConfirmer"/>
/// rattachée à ce même weekend estimé), <see cref="SoloDay"/> pour un jour de semaine isolé
/// (Lundi-Jeudi, jamais rattaché à un weekend), <see cref="Tail"/> pour la sous-section globale
/// <see cref="CalendrierSectionKind.AConfirmer"/>, toujours seule et en dernier, volontairement
/// hors hiérarchie weekend/jour.
/// </summary>
public enum CalendrierBlockKind
{
    Weekend,
    SoloDay,
    Tail,
}

/// <summary>
/// Un groupe de <see cref="CalendrierSection"/> tel qu'affiché sur l'écran Calendrier (issue #194),
/// déjà ordonné par <see cref="CalendrierService.GroupIntoBlocks"/>. Un <see cref="CalendrierBlockKind.Weekend"/>
/// peut ne contenir qu'une seule section : un Vendredi/Samedi/Dimanche isolé (aucun autre jour de ce
/// weekend n'a de Match) reste "weekend" au sens de ce regroupement.
/// </summary>
public sealed record CalendrierBlock(CalendrierBlockKind Kind, IReadOnlyList<CalendrierSection> Sections);

namespace HandballAsb.Web.Calendrier;

/// <summary>
/// Type de section de l'écran Calendrier (issue #190) : <see cref="Day"/> pour un jour exact daté
/// (en-tête "Samedi 26 septembre"), <see cref="JourAConfirmer"/> pour un Match à fenêtre estimée
/// seule (Journée FFHB, en fin de son weekend estimé), <see cref="AConfirmer"/> pour la section
/// globale des Matchs sans aucune date, tout en bas de la liste.
/// </summary>
public enum CalendrierSectionKind
{
    Day,
    JourAConfirmer,
    AConfirmer,
}

/// <summary>
/// Une section de l'écran Calendrier (issue #190), déjà ordonnée à sa place chronologique par
/// <see cref="CalendrierService.BuildSections"/>. <see cref="Date"/> porte le jour exact pour
/// <see cref="CalendrierSectionKind.Day"/>, le dimanche du weekend estimé (repère de tri interne,
/// jamais affiché) pour <see cref="CalendrierSectionKind.JourAConfirmer"/>, et reste nul pour
/// <see cref="CalendrierSectionKind.AConfirmer"/> (toujours en dernier).
/// </summary>
public sealed record CalendrierSection(CalendrierSectionKind Kind, DateTime? Date, IReadOnlyList<CalendrierMatchRow> Matches);

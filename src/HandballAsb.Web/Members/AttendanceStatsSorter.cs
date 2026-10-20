namespace HandballAsb.Web.Members;

/// <summary>Colonne de tri de la section Taux de présence (écran Statistiques, issue #121).</summary>
public enum AttendanceStatsSortColumn
{
    DisplayName,
    AttendanceRate,
    CompetitionSelections,
    OtherSelections,
    ReliabilityRate,
}

/// <summary>
/// Ordonne les lignes de la section Taux de présence selon la colonne choisie par l'Entraîneur/Admin
/// (boutons de tri de l'écran Statistiques). Pure — testée directement en unitaire.
/// </summary>
public static class AttendanceStatsSorter
{
    public static List<AttendanceStatsRow> Sort(
        IReadOnlyList<AttendanceStatsRow> rows, AttendanceStatsSortColumn column, bool descending,
        Guid? competitionId = null)
    {
        return column switch
        {
            AttendanceStatsSortColumn.AttendanceRate => descending
                ? rows.OrderByDescending(AttendanceRate).ThenBy(r => r.DisplayName, StringComparer.Ordinal).ToList()
                : rows.OrderBy(AttendanceRate).ThenBy(r => r.DisplayName, StringComparer.Ordinal).ToList(),
            AttendanceStatsSortColumn.CompetitionSelections => descending
                ? rows.OrderByDescending(r => SelectionCount(r, competitionId)).ThenBy(r => r.DisplayName, StringComparer.Ordinal).ToList()
                : rows.OrderBy(r => SelectionCount(r, competitionId)).ThenBy(r => r.DisplayName, StringComparer.Ordinal).ToList(),
            AttendanceStatsSortColumn.OtherSelections => descending
                ? rows.OrderByDescending(OtherSelectionCount).ThenBy(r => r.DisplayName, StringComparer.Ordinal).ToList()
                : rows.OrderBy(OtherSelectionCount).ThenBy(r => r.DisplayName, StringComparer.Ordinal).ToList(),
            AttendanceStatsSortColumn.ReliabilityRate => descending
                ? rows.OrderByDescending(ReliabilityRate).ThenBy(r => r.DisplayName, StringComparer.Ordinal).ToList()
                : rows.OrderBy(ReliabilityRate).ThenBy(r => r.DisplayName, StringComparer.Ordinal).ToList(),
            _ => descending
                ? rows.OrderByDescending(r => r.DisplayName, StringComparer.Ordinal).ToList()
                : rows.OrderBy(r => r.DisplayName, StringComparer.Ordinal).ToList(),
        };
    }

    // Sélections du Joueur dans la Compétition de la colonne triée (0 si la ligne ne la porte pas).
    private static int SelectionCount(AttendanceStatsRow row, Guid? competitionId) =>
        row.SelectionsByCompetition.FirstOrDefault(c => c.CompetitionId == competitionId)?.SelectionCount ?? 0;

    // Sélections du Joueur dans la colonne Autre (0 si l'Équipe n'a aucun Match créé à la main).
    private static int OtherSelectionCount(AttendanceStatsRow row) => row.OtherSelections?.SelectionCount ?? 0;

    // Total = 0 (pas encore d'Entraînement passé cette Saison) traité comme 0 % : pas de Réponse
    // à distinguer d'un 0/0, évite un état "sans valeur" séparé rien que pour le tri.
    private static double AttendanceRate(AttendanceStatsRow row) =>
        row.TotalTrainingCount == 0 ? 0 : (double)row.PresentTrainingCount / row.TotalTrainingCount;

    // Même convention que AttendanceRate : 0/0 (aucun Rdv passé) traité comme 0 %.
    private static double ReliabilityRate(AttendanceStatsRow row) =>
        row.TotalRdvCount == 0 ? 0 : (double)row.RespondedRdvCount / row.TotalRdvCount;
}

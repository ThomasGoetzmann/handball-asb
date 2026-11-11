using System.Text.Json.Serialization;

namespace HandballAsb.Web.Members;

/// <summary>
/// Une ligne renvoyée par la RPC <c>get_attendance_stats</c> (calcul des taux de présence en base),
/// convertie en <see cref="AttendanceStatsRow"/> par <see cref="ToAttendanceStatsRow"/>.
/// </summary>
public sealed class AttendanceStatsRpcRow
{
    [JsonPropertyName("user_id")]
    public Guid UserId { get; set; }

    [JsonPropertyName("display_name")]
    public string DisplayName { get; set; } = string.Empty;

    [JsonPropertyName("present_training_count")]
    public int PresentTrainingCount { get; set; }

    [JsonPropertyName("total_training_count")]
    public int TotalTrainingCount { get; set; }

    [JsonPropertyName("responded_rdv_count")]
    public int RespondedRdvCount { get; set; }

    [JsonPropertyName("total_rdv_count")]
    public int TotalRdvCount { get; set; }

    [JsonPropertyName("selections")]
    public List<AttendanceStatsRpcSelection> Selections { get; set; } = [];

    [JsonPropertyName("other_selections")]
    public AttendanceStatsRpcOtherSelection? OtherSelections { get; set; }

    public AttendanceStatsRow ToAttendanceStatsRow() => new(
        UserId,
        DisplayName,
        PresentTrainingCount,
        TotalTrainingCount,
        Selections
            .Select(s => new CompetitionSelectionStat(s.CompetitionId, s.Label, s.SelectionCount, s.KnownMatchCount))
            .ToList(),
        RespondedRdvCount,
        TotalRdvCount,
        OtherSelections is null ? null : new OtherSelectionStat(OtherSelections.SelectionCount, OtherSelections.KnownMatchCount));
}

public sealed class AttendanceStatsRpcSelection
{
    [JsonPropertyName("competition_id")]
    public Guid CompetitionId { get; set; }

    [JsonPropertyName("label")]
    public string Label { get; set; } = string.Empty;

    [JsonPropertyName("selection_count")]
    public int SelectionCount { get; set; }

    [JsonPropertyName("known_match_count")]
    public int KnownMatchCount { get; set; }
}

public sealed class AttendanceStatsRpcOtherSelection
{
    [JsonPropertyName("selection_count")]
    public int SelectionCount { get; set; }

    [JsonPropertyName("known_match_count")]
    public int KnownMatchCount { get; set; }
}

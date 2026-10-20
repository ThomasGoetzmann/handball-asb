using Newtonsoft.Json;

namespace HandballAsb.Web.Members;

/// <summary>
/// Une ligne renvoyée par la RPC <c>get_attendance_stats</c> (calcul des taux de présence en base),
/// convertie en <see cref="AttendanceStatsRow"/> par <see cref="ToAttendanceStatsRow"/>.
/// </summary>
public sealed class AttendanceStatsRpcRow
{
    [JsonProperty("user_id")]
    public Guid UserId { get; set; }

    [JsonProperty("display_name")]
    public string DisplayName { get; set; } = string.Empty;

    [JsonProperty("present_training_count")]
    public int PresentTrainingCount { get; set; }

    [JsonProperty("total_training_count")]
    public int TotalTrainingCount { get; set; }

    [JsonProperty("responded_rdv_count")]
    public int RespondedRdvCount { get; set; }

    [JsonProperty("total_rdv_count")]
    public int TotalRdvCount { get; set; }

    [JsonProperty("selections")]
    public List<AttendanceStatsRpcSelection> Selections { get; set; } = [];

    [JsonProperty("other_selections")]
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
    [JsonProperty("competition_id")]
    public Guid CompetitionId { get; set; }

    [JsonProperty("label")]
    public string Label { get; set; } = string.Empty;

    [JsonProperty("selection_count")]
    public int SelectionCount { get; set; }

    [JsonProperty("known_match_count")]
    public int KnownMatchCount { get; set; }
}

public sealed class AttendanceStatsRpcOtherSelection
{
    [JsonProperty("selection_count")]
    public int SelectionCount { get; set; }

    [JsonProperty("known_match_count")]
    public int KnownMatchCount { get; set; }
}

using Newtonsoft.Json;

namespace HandballAsb.Web.Trainings;

/// <summary>Une ligne de la RPC <c>get_my_team_options</c>, convertie en <see cref="TrainingTeamOption"/>.</summary>
public sealed class TeamOptionRpcRow
{
    [JsonProperty("team_id")]
    public Guid TeamId { get; set; }

    [JsonProperty("team_name")]
    public string TeamName { get; set; } = string.Empty;

    [JsonProperty("is_player")]
    public bool IsPlayer { get; set; }

    [JsonProperty("is_coach_or_admin")]
    public bool IsCoachOrAdmin { get; set; }

    [JsonProperty("can_see_stats")]
    public bool CanSeeStats { get; set; }

    public TrainingTeamOption ToTeamOption() => new(TeamId, TeamName, IsPlayer, IsCoachOrAdmin, CanSeeStats);
}

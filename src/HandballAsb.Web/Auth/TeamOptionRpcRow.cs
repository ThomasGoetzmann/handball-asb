using System.Text.Json.Serialization;

namespace HandballAsb.Web.Auth;

/// <summary>Une ligne de la RPC <c>get_my_team_options</c>, convertie en <see cref="TeamOption"/>.</summary>
public sealed class TeamOptionRpcRow
{
    [JsonPropertyName("team_id")]
    public Guid TeamId { get; set; }

    [JsonPropertyName("team_name")]
    public string TeamName { get; set; } = string.Empty;

    [JsonPropertyName("is_player")]
    public bool IsPlayer { get; set; }

    [JsonPropertyName("is_coach_or_admin")]
    public bool IsCoachOrAdmin { get; set; }

    [JsonPropertyName("can_see_stats")]
    public bool CanSeeStats { get; set; }

    public TeamOption ToTeamOption() => new(TeamId, TeamName, IsPlayer, IsCoachOrAdmin, CanSeeStats);
}

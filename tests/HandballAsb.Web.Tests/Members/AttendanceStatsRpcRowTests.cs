using HandballAsb.Web.Members;
using Newtonsoft.Json;

namespace HandballAsb.Web.Tests.Members;

/// <summary>
/// Tests unitaires du contrat JSON de la RPC <c>get_attendance_stats</c> vers
/// <see cref="AttendanceStatsRow"/> — pure, aucun accès Supabase.
/// </summary>
public class AttendanceStatsRpcRowTests
{
    private const string Payload = """
        [{
          "user_id": "11111111-1111-1111-1111-111111111111",
          "display_name": "Alice",
          "present_training_count": 2,
          "total_training_count": 3,
          "responded_rdv_count": 4,
          "total_rdv_count": 5,
          "selections": [
            {"competition_id": "22222222-2222-2222-2222-222222222222", "label": "SM1", "selection_count": 1, "known_match_count": 3}
          ]
        }]
        """;

    [Fact]
    public void ConvertitLaLigneRpcEnAttendanceStatsRow()
    {
        // Arrange
        var rpcRows = JsonConvert.DeserializeObject<List<AttendanceStatsRpcRow>>(Payload)!;

        // Act
        var row = rpcRows.Single().ToAttendanceStatsRow();

        // Assert
        var selection = row.SelectionsByCompetition.Single();
        Assert.Multiple(
            () => Assert.Equal(Guid.Parse("11111111-1111-1111-1111-111111111111"), row.UserId),
            () => Assert.Equal("Alice", row.DisplayName),
            () => Assert.Equal((2, 3, 4, 5), (row.PresentTrainingCount, row.TotalTrainingCount, row.RespondedRdvCount, row.TotalRdvCount)),
            () => Assert.Equal(("SM1", 1, 3), (selection.Label, selection.SelectionCount, selection.KnownMatchCount)),
            () => Assert.Equal(Guid.Parse("22222222-2222-2222-2222-222222222222"), selection.CompetitionId));
    }

    [Fact]
    public void ConvertitLesSelectionsAutre()
    {
        // Arrange
        const string payload = """
            [{"user_id": "11111111-1111-1111-1111-111111111111", "display_name": "Alice", "selections": [],
              "other_selections": {"selection_count": 1, "known_match_count": 2}}]
            """;
        var rpcRows = JsonConvert.DeserializeObject<List<AttendanceStatsRpcRow>>(payload)!;

        // Act
        var row = rpcRows.Single().ToAttendanceStatsRow();

        // Assert
        Assert.Equal(new OtherSelectionStat(1, 2), row.OtherSelections);
    }

    [Fact]
    public void SansMatchCreeALaMain_SelectionsAutreNulles()
    {
        // Arrange : la RPC renvoie null quand l'Équipe n'a aucun Match créé à la main sur la Saison.
        const string payload = """
            [{"user_id": "11111111-1111-1111-1111-111111111111", "display_name": "Alice", "selections": [], "other_selections": null}]
            """;
        var rpcRows = JsonConvert.DeserializeObject<List<AttendanceStatsRpcRow>>(payload)!;

        // Act
        var row = rpcRows.Single().ToAttendanceStatsRow();

        // Assert
        Assert.Null(row.OtherSelections);
    }
}

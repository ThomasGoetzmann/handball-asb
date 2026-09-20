using HandballAsb.Web.Matches;

namespace HandballAsb.Web.Tests.Matches;

/// <summary>
/// Tests unitaires de <c>MatchService.BuildRoster</c> — répartition Présent/Absent/Sans réponse à
/// partir des Réponses d'un Match, affichée triée par ordre alphabétique (issue tri alphabétique).
/// Pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class MatchServiceBuildRosterTests
{
    private static MatchService.ResponseSummary Response(string value) => new(Guid.NewGuid(), value);

    [Fact]
    public void TrieLesPresentsParOrdreAlphabetique()
    {
        // Arrange
        var zoe = Guid.NewGuid();
        var alice = Guid.NewGuid();
        var displayNameByUserId = new Dictionary<Guid, string> { [zoe] = "Zoé", [alice] = "Alice" };
        var responsesByUserId = new Dictionary<Guid, MatchService.ResponseSummary>
        {
            [zoe] = Response("present"),
            [alice] = Response("present"),
        };

        // Act
        var roster = MatchService.BuildRoster(
            [zoe, alice], displayNameByUserId, responsesByUserId, new Dictionary<Guid, DateTime>());

        // Assert
        Assert.Equal(["Alice", "Zoé"], roster.Present.Select(p => p.Name));
    }

    [Fact]
    public void TrieLesAbsentsParOrdreAlphabetique()
    {
        // Arrange
        var zoe = Guid.NewGuid();
        var alice = Guid.NewGuid();
        var displayNameByUserId = new Dictionary<Guid, string> { [zoe] = "Zoé", [alice] = "Alice" };
        var responsesByUserId = new Dictionary<Guid, MatchService.ResponseSummary>
        {
            [zoe] = Response("absent"),
            [alice] = Response("absent"),
        };

        // Act
        var roster = MatchService.BuildRoster(
            [zoe, alice], displayNameByUserId, responsesByUserId, new Dictionary<Guid, DateTime>());

        // Assert
        Assert.Equal(["Alice", "Zoé"], roster.Absent);
    }

    [Fact]
    public void TrieLesSansReponseParOrdreAlphabetique()
    {
        // Arrange
        var zoe = Guid.NewGuid();
        var alice = Guid.NewGuid();
        var displayNameByUserId = new Dictionary<Guid, string> { [zoe] = "Zoé", [alice] = "Alice" };

        // Act
        var roster = MatchService.BuildRoster(
            [zoe, alice], displayNameByUserId, new Dictionary<Guid, MatchService.ResponseSummary>(), new Dictionary<Guid, DateTime>());

        // Assert
        Assert.Equal(["Alice", "Zoé"], roster.Unknown);
    }

    [Fact]
    public void ConserveLEtatDeSelectionDuJoueurPresentApresLeTri()
    {
        // Arrange
        var zoe = Guid.NewGuid();
        var alice = Guid.NewGuid();
        var displayNameByUserId = new Dictionary<Guid, string> { [zoe] = "Zoé", [alice] = "Alice" };
        var zoeResponse = Response("present");
        var responsesByUserId = new Dictionary<Guid, MatchService.ResponseSummary>
        {
            [zoe] = zoeResponse,
            [alice] = Response("present"),
        };
        var selectedAtByResponseId = new Dictionary<Guid, DateTime> { [zoeResponse.ResponseId] = new(2026, 1, 1) };

        // Act
        var roster = MatchService.BuildRoster([zoe, alice], displayNameByUserId, responsesByUserId, selectedAtByResponseId);

        // Assert
        Assert.True(roster.Present.Single(p => p.Name == "Zoé").Selected);
    }
}

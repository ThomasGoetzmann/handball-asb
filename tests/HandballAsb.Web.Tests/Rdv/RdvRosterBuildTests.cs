using HandballAsb.Web.Rdv;

namespace HandballAsb.Web.Tests.Rdv;

/// <summary>
/// Tests unitaires de <c>RdvRoster.Build</c> — répartition Présent/Absent/Sans réponse à partir des
/// Réponses d'un Rdv (Entraînement ou Match), affichée triée par ordre alphabétique (issue tri
/// alphabétique). Pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class RdvRosterBuildTests
{
    private static ResponseSummary Response(string value) => new(Guid.NewGuid(), value);

    private static ActivePlayers Players(params (Guid Id, string Name)[] players) =>
        new(players.Select(p => p.Id).ToList(), players.ToDictionary(p => p.Id, p => p.Name));

    private static readonly IReadOnlyDictionary<Guid, DateTime> NoSelection = new Dictionary<Guid, DateTime>();

    [Fact]
    public void TrieLesPresentsParOrdreAlphabetique()
    {
        // Arrange
        var zoe = Guid.NewGuid();
        var alice = Guid.NewGuid();
        var responses = new Dictionary<Guid, ResponseSummary> { [zoe] = Response("present"), [alice] = Response("present") };

        // Act
        var roster = RdvRoster.Build(Players((zoe, "Zoé"), (alice, "Alice")), responses, NoSelection);

        // Assert
        Assert.Equal(["Alice", "Zoé"], roster.Present.Select(p => p.Name));
    }

    [Fact]
    public void TrieLesAbsentsParOrdreAlphabetique()
    {
        // Arrange
        var zoe = Guid.NewGuid();
        var alice = Guid.NewGuid();
        var responses = new Dictionary<Guid, ResponseSummary> { [zoe] = Response("absent"), [alice] = Response("absent") };

        // Act
        var roster = RdvRoster.Build(Players((zoe, "Zoé"), (alice, "Alice")), responses, NoSelection);

        // Assert
        Assert.Equal(["Alice", "Zoé"], roster.Absent);
    }

    [Fact]
    public void TrieLesSansReponseParOrdreAlphabetique()
    {
        // Arrange
        var zoe = Guid.NewGuid();
        var alice = Guid.NewGuid();

        // Act
        var roster = RdvRoster.Build(
            Players((zoe, "Zoé"), (alice, "Alice")), new Dictionary<Guid, ResponseSummary>(), NoSelection);

        // Assert
        Assert.Equal(["Alice", "Zoé"], roster.Unknown);
    }

    [Fact]
    public void RepartitEntrePresentAbsentEtSansReponseSelonLaReponse()
    {
        // Arrange
        var present = Guid.NewGuid();
        var absent = Guid.NewGuid();
        var sansReponse = Guid.NewGuid();
        var responses = new Dictionary<Guid, ResponseSummary> { [present] = Response("present"), [absent] = Response("absent") };

        // Act
        var roster = RdvRoster.Build(
            Players((present, "Alice"), (absent, "Bob"), (sansReponse, "Chloé")), responses, NoSelection);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(["Alice"], roster.Present.Select(p => p.Name)),
            () => Assert.Equal(["Bob"], roster.Absent),
            () => Assert.Equal(["Chloé"], roster.Unknown));
    }

    [Fact]
    public void ConserveLEtatDeSelectionDuJoueurPresentApresLeTri()
    {
        // Arrange
        var zoe = Guid.NewGuid();
        var alice = Guid.NewGuid();
        var zoeResponse = Response("present");
        var responses = new Dictionary<Guid, ResponseSummary> { [zoe] = zoeResponse, [alice] = Response("present") };
        var selectedAtByResponseId = new Dictionary<Guid, DateTime> { [zoeResponse.ResponseId] = new(2026, 1, 1) };

        // Act
        var roster = RdvRoster.Build(Players((zoe, "Zoé"), (alice, "Alice")), responses, selectedAtByResponseId);

        // Assert
        Assert.True(roster.Present.Single(p => p.Name == "Zoé").Selected);
    }

    [Fact]
    public void IgnoreLesReponsesDeNonJoueurs()
    {
        // Arrange
        var joueur = Guid.NewGuid();
        var entraineur = Guid.NewGuid();
        var responses = new Dictionary<Guid, ResponseSummary> { [joueur] = Response("present"), [entraineur] = Response("present") };

        // Act
        var roster = RdvRoster.Build(Players((joueur, "Alice")), responses, NoSelection);

        // Assert
        Assert.Equal(["Alice"], roster.Present.Select(p => p.Name));
    }

    [Fact]
    public void ReporteLHeureDeSelectionDUnJoueurSelectionne()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var response = Response("present");
        var selectedAt = new DateTime(2026, 10, 10, 12, 0, 0, DateTimeKind.Utc);
        var responses = new Dictionary<Guid, ResponseSummary> { [userId] = response };
        var selection = new Dictionary<Guid, DateTime> { [response.ResponseId] = selectedAt };

        // Act
        var roster = RdvRoster.Build(Players((userId, "Alice")), responses, selection);

        // Assert
        var player = Assert.Single(roster.Present);
        Assert.True(player is { Selected: true } && player.SelectedAt == selectedAt);
    }

    [Fact]
    public void LaissePasDHeureDeSelectionPourUnJoueurNonSelectionne()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var responses = new Dictionary<Guid, ResponseSummary> { [userId] = Response("present") };

        // Act
        var roster = RdvRoster.Build(Players((userId, "Alice")), responses, NoSelection);

        // Assert
        var player = Assert.Single(roster.Present);
        Assert.True(player is { Selected: false, SelectedAt: null });
    }
}

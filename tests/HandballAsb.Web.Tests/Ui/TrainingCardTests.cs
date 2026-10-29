using Bunit;
using HandballAsb.Web.Components.Trainings;
using HandballAsb.Web.Trainings;

namespace HandballAsb.Web.Tests.Ui;

/// <summary>Carte Entraînement (issue #20) : boutons de Réponse, roster, état annulé.</summary>
public sealed class TrainingCardTests : ComponentTestContext
{
    private static readonly string[] TwentyFourUnknownNames = Enumerable.Range(2, 24).Select(i => $"Joueur {i:00}").ToArray();

    [Fact]
    public void Joueur_SansReponse_VoitLesBoutonsDeReponse()
    {
        // Act
        var cut = RenderCard(Occurrence(), isPlayer: true, isCoachOrAdmin: false);

        // Assert
        Assert.NotEmpty(cut.FindAll("button.btn-present"));
    }

    [Fact]
    public void EntraineurSansAdhesionJoueur_NeVoitPasLesBoutonsDeReponse()
    {
        // Act
        var cut = RenderCard(Occurrence(), isPlayer: false, isCoachOrAdmin: true);

        // Assert
        Assert.Empty(cut.FindAll("button.btn-present"));
    }

    [Fact]
    public void Repondue_AfficheLaReponseEtLeDecompteDuRoster()
    {
        // Arrange
        var occurrence = Occurrence() with { PresentNames = ["Joueur 01"], UnknownNames = TwentyFourUnknownNames, MyResponse = "present" };

        // Act
        var cut = RenderCard(occurrence, isPlayer: true, isCoachOrAdmin: false);

        // Assert
        Assert.Multiple(
            () => Assert.Contains("Présent", cut.Find(".responded-row").TextContent),
            () => Assert.Equal("1 présent, 0 absent, 24 sans réponse", Normalize(cut.Find(".summary-line").TextContent)));
    }

    [Fact]
    public void Annulee_PourUnEntraineur_EstGriseeRepliee_EtRetablissable()
    {
        // Arrange : une occurrence annulée est toujours matérialisée (TrainingId non nul).
        var occurrence = Occurrence() with { TrainingId = Guid.NewGuid(), Cancelled = true };

        // Act
        var cut = RenderCard(occurrence, isPlayer: true, isCoachOrAdmin: true);

        // Assert
        Assert.Multiple(
            () => Assert.Contains("muted", cut.Find(".card").ClassList),
            () => Assert.NotEmpty(cut.FindAll(".cancelled-badge")),
            () => Assert.Empty(cut.FindAll("button.chevron")),
            () => Assert.Empty(cut.FindAll("button.btn-present, button.btn-absent")),
            () => Assert.Empty(cut.FindAll(".summary-line")),
            () => Assert.NotEmpty(cut.FindAll("button.restore")));
    }

    [Fact]
    public void SansLibelle_LaDateNAfficheQueLeJour()
    {
        // Act
        var cut = RenderCard(Occurrence(), isPlayer: true, isCoachOrAdmin: false);

        // Assert
        Assert.DoesNotContain(" - ", cut.Find(".when-date").TextContent);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AvecLibelle_LaDateEstSuivieDuLibelle_MemeAnnuleOuTermine(bool cancelled, bool finished)
    {
        // Arrange
        var occurrence = Occurrence() with { TrainingId = Guid.NewGuid(), Label = "Match interne", Cancelled = cancelled, Finished = finished };

        // Act
        var cut = RenderCard(occurrence, isPlayer: true, isCoachOrAdmin: false);

        // Assert
        Assert.EndsWith(" - Match interne", cut.Find(".when-date").TextContent);
    }

    private IRenderedComponent<TrainingCard> RenderCard(TrainingCardViewModel occurrence, bool isPlayer, bool isCoachOrAdmin) =>
        Render<TrainingCard>(parameters => parameters
            .Add(card => card.Occurrence, occurrence)
            .Add(card => card.IsPlayer, isPlayer)
            .Add(card => card.IsCoachOrAdmin, isCoachOrAdmin));

    private static TrainingCardViewModel Occurrence()
    {
        var startsAt = DateTime.UtcNow.AddDays(3);
        return new TrainingCardViewModel(
            TeamId: Guid.NewGuid(),
            TrainingId: null,
            StartsAt: startsAt,
            EndsAt: startsAt.AddHours(2),
            Cancelled: false,
            Finished: false,
            Source: null,
            PresentNames: [],
            AbsentNames: [],
            UnknownNames: [],
            MyResponse: null,
            CancellationReason: null,
            Label: null);
    }

    private static string Normalize(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Replace(" ,", ",");
}

using Bunit;
using HandballAsb.Web.Components.Matches;
using HandballAsb.Web.Matches;
using HandballAsb.Web.Models;
using HandballAsb.Web.Rdv;

namespace HandballAsb.Web.Tests.Ui;

/// <summary>Carte Match (issue #22) : boutons de Réponse, Match pas encore daté, pastille et adresse.</summary>
public sealed class MatchCardTests : ComponentTestContext
{
    [Fact]
    public void EntraineurSansAdhesionJoueur_NeVoitPasLesBoutonsDeReponse()
    {
        // Act
        var cut = RenderCard(Match(), isPlayer: false, isCoachOrAdmin: true);

        // Assert
        Assert.Empty(cut.FindAll("button.btn-present"));
    }

    [Fact]
    public void Joueur_SansReponse_VoitLesBoutonsDeReponse()
    {
        // Act
        var cut = RenderCard(Match(), isPlayer: true, isCoachOrAdmin: false);

        // Assert
        Assert.NotEmpty(cut.FindAll("button.btn-present"));
    }

    [Fact]
    public void NonDate_NAffichePasDeDateNiDeReponses()
    {
        // Arrange : pas encore un Rdv (CONTEXT.md), même pour un Joueur.
        var match = Match() with { StartsAt = null };

        // Act
        var cut = RenderCard(match, isPlayer: true, isCoachOrAdmin: false);

        // Assert
        Assert.Multiple(
            () => Assert.Contains("Date à confirmer", cut.Find(".when-date").TextContent),
            () => Assert.Empty(cut.FindAll("button.chevron")),
            () => Assert.Empty(cut.FindAll("button.btn-present")),
            () => Assert.Empty(cut.FindAll(".summary-line")));
    }

    [Fact]
    public void AvecUneAdresse_AfficheLaPastilleDeCompetitionEtUnLienMaps()
    {
        // Arrange
        var match = Match() with { Location = "Gymnase de Betschdorf" };

        // Act
        var cut = RenderCard(match, isPlayer: true, isCoachOrAdmin: false);

        // Assert
        Assert.Multiple(
            () => Assert.Equal("SM1", cut.Find(".competition-pill").TextContent),
            () => Assert.StartsWith("https://www.google.com/maps/search", cut.Find(".where a").GetAttribute("href")));
    }

    [Theory]
    [InlineData(MatchSource.Manual, true)]
    [InlineData(MatchSource.FfhbModifiedManually, false)]
    [InlineData(MatchSource.FfhbScraping, false)]
    public void SeulUnMatchCreeALaMainEstSupprimable(string source, bool deletable)
    {
        // Arrange : un Match FFHB supprimé serait recréé par la synchro (issue #207).
        var match = Match() with { Source = source };

        // Act
        var cut = RenderCard(match, isPlayer: false, isCoachOrAdmin: true);
        cut.Find("button.menu-trigger").Click();

        // Assert
        Assert.Equal(deletable, cut.FindAll("button.menu-item.danger").Count > 0);
    }

    [Fact]
    public void MatchEnCours_AfficheEnCoursEtPasTermine()
    {
        // Arrange : Finished reste vrai dès le début (Réponse figée), InProgress prime sur le badge.
        var match = Match() with { Finished = true, InProgress = true };

        // Act
        var cut = RenderCard(match, isPlayer: true, isCoachOrAdmin: false);

        // Assert
        var badge = cut.Find(".cancelled-badge");
        Assert.Multiple(
            () => Assert.Equal("En cours", badge.TextContent),
            () => Assert.Contains("status-live", badge.ClassList));
    }

    [Fact]
    public void MatchTermineHorsEnCours_AfficheTermine()
    {
        // Arrange
        var match = Match() with { Finished = true };

        // Act
        var cut = RenderCard(match, isPlayer: true, isCoachOrAdmin: false);

        // Assert
        var badge = cut.Find(".cancelled-badge");
        Assert.Multiple(
            () => Assert.Equal("Terminé", badge.TextContent),
            () => Assert.Contains("status-finished", badge.ClassList));
    }

    [Fact]
    public void MatchAnnuleEnCours_AfficheAnnule()
    {
        // Arrange
        var match = Match() with { Cancelled = true, Finished = true, InProgress = true };

        // Act
        var cut = RenderCard(match, isPlayer: true, isCoachOrAdmin: false);

        // Assert
        Assert.Equal("Annulé", cut.Find(".cancelled-badge").TextContent);
    }

    [Fact]
    public void CopieDeLaSelectionAcceptee_AfficheLaConfirmation()
    {
        // Arrange
        var cut = RenderCard(MatchWithSelection(), isPlayer: false, isCoachOrAdmin: true);
        cut.Find("button.menu-trigger").Click();

        // Act
        CopySelectionButton(cut).Click();

        // Assert
        cut.WaitForAssertion(() => Assert.Contains("Sélection copiée ✓", CopySelectionButton(cut).TextContent));
    }

    [Fact]
    public void CopieDeLaSelectionRefusee_NAffichePasDeConfirmation()
    {
        // Arrange
        JSInterop.SetupVoid("navigator.clipboard.writeText", _ => true).SetException(new Microsoft.JSInterop.JSException("NotAllowedError"));
        var cut = RenderCard(MatchWithSelection(), isPlayer: false, isCoachOrAdmin: true);
        cut.Find("button.menu-trigger").Click();

        // Act
        CopySelectionButton(cut).Click();

        // Assert
        Assert.Contains("Copier la Sélection", CopySelectionButton(cut).TextContent);
    }

    private static AngleSharp.Dom.IElement CopySelectionButton(IRenderedComponent<MatchCard> cut) =>
        cut.FindAll("button.menu-item").Single(button => button.TextContent.Contains("Sélection"));

    private static MatchCardViewModel MatchWithSelection() => Match() with
    {
        PresentPlayers = [new PresentPlayer(Guid.NewGuid(), Guid.NewGuid(), "Léa", Selected: true, SelectedAt: DateTime.UtcNow)],
    };

    private IRenderedComponent<MatchCard> RenderCard(MatchCardViewModel match, bool isPlayer, bool isCoachOrAdmin) =>
        Render<MatchCard>(parameters => parameters
            .Add(card => card.Match, match)
            .Add(card => card.IsPlayer, isPlayer)
            .Add(card => card.IsCoachOrAdmin, isCoachOrAdmin));

    private static MatchCardViewModel Match() => new(
        MatchId: Guid.NewGuid(),
        StartsAt: DateTime.UtcNow.AddDays(5),
        CompetitionId: Guid.NewGuid(),
        CompetitionLabel: "SM1",
        Opponent: "Haguenau",
        IsHome: true,
        Location: null,
        LocationLat: null,
        LocationLon: null,
        EstimatedWindowStart: null,
        EstimatedWindowEnd: null,
        Source: MatchSource.FfhbScraping,
        Cancelled: false,
        Finished: false,
        InProgress: false,
        TeamId: Guid.NewGuid(),
        PresentPlayers: [],
        AbsentNames: [],
        UnknownNames: [],
        MyResponse: null);
}

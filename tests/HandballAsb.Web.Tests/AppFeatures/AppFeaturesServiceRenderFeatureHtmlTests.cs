using HandballAsb.Web.AppFeatures;

namespace HandballAsb.Web.Tests.AppFeatures;

/// <summary>
/// Tests unitaires de <c>AppFeaturesService.RenderFeatureHtml</c> — pure, aucun accès réseau,
/// donc testable directement.
/// </summary>
public class AppFeaturesServiceRenderFeatureHtmlTests
{
    [Fact]
    public void TexteSansGrasRenduTelQuel()
    {
        // Arrange
        var feature = "Fonctionnalite sans gras";

        // Act
        var html = AppFeaturesService.RenderFeatureHtml(feature);

        // Assert
        Assert.Equal("Fonctionnalite sans gras", html);
    }

    [Fact]
    public void SegmentEntoureDeDoubleEtoilesRenduEnStrong()
    {
        // Arrange
        var feature = "Affichage des **prochains matchs** du club";

        // Act
        var html = AppFeaturesService.RenderFeatureHtml(feature);

        // Assert
        Assert.Equal("Affichage des <strong>prochains matchs</strong> du club", html);
    }

    [Fact]
    public void PlusieursSegmentsEnGrasSurUneMemeLigne()
    {
        // Arrange
        var feature = "**Selection** des joueurs pour un **match**";

        // Act
        var html = AppFeaturesService.RenderFeatureHtml(feature);

        // Assert
        Assert.Equal("<strong>Selection</strong> des joueurs pour un <strong>match</strong>", html);
    }

    [Fact]
    public void CaracteresHtmlEchappesEnDehorsDuGras()
    {
        // Arrange : contenu hypothétique, jamais présent aujourd'hui dans features.txt.
        var feature = "Test <script> & **gras**";

        // Act
        var html = AppFeaturesService.RenderFeatureHtml(feature);

        // Assert
        Assert.Equal("Test &lt;script&gt; &amp; <strong>gras</strong>", html);
    }
}

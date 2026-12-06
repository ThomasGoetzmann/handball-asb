using Bunit;
using HandballAsb.Web.Components.Preferences;

namespace HandballAsb.Web.Tests.Ui;

/// <summary>Réglage à segments illustrés : un aperçu et un libellé par choix, le choix actif est marqué.</summary>
public sealed class PreferenceSegmentsTests : ComponentTestContext
{
    private static readonly PreferenceChoice<int>[] Choices =
    [
        new(1, "Un", PreferencePreviews.Months(1)),
        new(2, "Deux", PreferencePreviews.Marker(20)),
    ];

    private IRenderedComponent<PreferenceSegments<int>> RenderWith(int value, Action<int>? onSelected = null) =>
        Render<PreferenceSegments<int>>(parameters => parameters
            .Add(p => p.Title, "Titre")
            .Add(p => p.Icon, "bi-house")
            .Add(p => p.Choices, Choices)
            .Add(p => p.Value, value)
            .Add(p => p.OnSelected, onSelected ?? (_ => { })));

    [Fact]
    public void ChaqueChoix_AfficheUnApercuEtSonLibelle()
    {
        // Act
        var cut = RenderWith(1);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(["Un", "Deux"], cut.FindAll("button").Select(button => button.TextContent.Trim())),
            () => Assert.Equal(2, cut.FindAll("button .preference-preview svg").Count));
    }

    [Fact]
    public void SeulLeChoixCourant_EstMarqueActif()
    {
        // Act
        var cut = RenderWith(2);

        // Assert
        Assert.Equal(["false", "true"], cut.FindAll("button").Select(button => button.GetAttribute("aria-pressed")));
    }

    [Fact]
    public void CliquerUnChoix_RemonteSaValeur()
    {
        // Arrange
        var selected = 0;
        var cut = RenderWith(1, value => selected = value);

        // Act
        cut.FindAll("button")[1].Click();

        // Assert
        Assert.Equal(2, selected);
    }
}

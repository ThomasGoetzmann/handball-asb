using Bunit;
using HandballAsb.Web.Components;
using HandballAsb.Web.Device;
using HandballAsb.Web.Theme;
using Microsoft.Extensions.DependencyInjection;

namespace HandballAsb.Web.Tests.Ui;

/// <summary>Messages liés à un style : affichés une fois, uniquement dans ce style.</summary>
public sealed class NoticeBannerTests : ComponentTestContext
{
    [Fact]
    public void StyleParDefaut_AfficheLesVoeux()
    {
        // Act
        var cut = Render<NoticeBanner>();

        // Assert
        Assert.Contains("Joyeux Noël", cut.Find(".notice-banner").TextContent);
    }

    [Fact]
    public void ApresOK_NeReapparaitPas()
    {
        // Arrange
        Render<NoticeBanner>().Find(".notice-banner button").Click();

        // Act
        var cut = Render<NoticeBanner>();

        // Assert
        Assert.Empty(cut.FindAll(".notice-banner"));
    }

    [Fact]
    public void StyleNouvelAn_AfficheLAnnonceDuNouvelAn()
    {
        // Arrange
        Services.GetRequiredService<DevicePreferences>().Style = StylePreference.NouvelAn;

        // Act
        var cut = Render<NoticeBanner>();

        // Assert
        Assert.Contains("Place au Nouvel An", cut.Find(".notice-banner").TextContent);
    }

    [Theory]
    [InlineData(StylePreference.Rectangulaire)]
    [InlineData(StylePreference.Arrondi)]
    public void StyleClassiqueOuModerne_NAffichePasLesVoeux_MemeSiOnRevientEnNoel(StylePreference style)
    {
        // Arrange
        var preferences = Services.GetRequiredService<DevicePreferences>();
        preferences.Style = style;

        // Act
        var onOtherStyle = Render<NoticeBanner>();
        preferences.Style = StylePreference.Noel;
        var backToNoel = Render<NoticeBanner>();

        // Assert
        Assert.Empty(onOtherStyle.FindAll(".notice-banner"));
        Assert.Empty(backToNoel.FindAll(".notice-banner"));
    }
}

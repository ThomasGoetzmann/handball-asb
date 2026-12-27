using HandballAsb.Web.Device;
using HandballAsb.Web.Home;
using HandballAsb.Web.Matches;
using HandballAsb.Web.Models;
using HandballAsb.Web.Theme;

namespace HandballAsb.Web.Tests.Device;

/// <summary>
/// Les clés et formats ci-dessous sont ceux déjà présents sur les appareils des Utilisateurs :
/// ces tests échouent si un refactoring les change, ce qui réinitialiserait les préférences.
/// </summary>
public class DevicePreferencesTests
{
    [Fact]
    public void LitLesValeursHistoriquesEnregistreesParLesAnciensStores()
    {
        // Arrange
        var storage = new InMemoryDeviceStorage();
        storage.Values["handball-asb.preferences.match-horizon"] = nameof(MatchDisplayHorizon.OneMonth);
        storage.Values["handball-asb.preferences.home-view"] = nameof(HomeViewPreference.Calendrier);
        storage.Values["handball-asb.preferences.past-rdv-visibility"] = nameof(PastRdvVisibilityPreference.NextDay);
        storage.Values["handball-asb.preferences.theme"] = nameof(ThemePreference.Dark);
        storage.Values["handball-asb.preferences.stats-start-month"] = "2026-10";
        var preferences = new DevicePreferences(storage);

        // Act
        var read = (preferences.MatchHorizon, preferences.HomeView, preferences.PastRdvVisibility, preferences.Theme, preferences.StatsStartMonth);

        // Assert
        Assert.Equal(
            (MatchDisplayHorizon.OneMonth, HomeViewPreference.Calendrier, PastRdvVisibilityPreference.NextDay, ThemePreference.Dark, "2026-10"),
            read);
    }

    [Fact]
    public void StyleParDefaut_EstNoel()
    {
        // Arrange
        var preferences = new DevicePreferences(new InMemoryDeviceStorage());

        // Act
        var style = preferences.Style;

        // Assert
        Assert.Equal(StylePreference.Noel, style);
    }

    /// <summary>
    /// index.html lit cette clé et cette valeur en dur avant le démarrage de l'app (choix de la
    /// feuille de style) : les deux doivent rester synchronisés.
    /// </summary>
    [Theory]
    [InlineData(StylePreference.Arrondi, "Arrondi")]
    [InlineData(StylePreference.Noel, "Noel")]
    [InlineData(StylePreference.NouvelAn, "NouvelAn")]
    public void StyleChoisi_EcritLaCleEtLaValeurLuesParIndexHtml(StylePreference style, string storedValue)
    {
        // Arrange
        var storage = new InMemoryDeviceStorage();
        var preferences = new DevicePreferences(storage);

        // Act
        preferences.Style = style;

        // Assert
        Assert.Equal(storedValue, storage.Values["handball-asb.preferences.style"]);
    }

    [Fact]
    public void EcritSousLesClesEtFormatsHistoriques()
    {
        // Arrange
        var storage = new InMemoryDeviceStorage();
        var preferences = new DevicePreferences(storage);

        // Act
        preferences.MatchHorizon = MatchDisplayHorizon.OneMonth;
        preferences.HomeView = HomeViewPreference.Calendrier;
        preferences.PastRdvVisibility = PastRdvVisibilityPreference.NextDay;
        preferences.Theme = ThemePreference.Light;
        preferences.StatsStartMonth = "2026-10";

        // Assert
        Assert.Equal(
            new Dictionary<string, string>
            {
                ["handball-asb.preferences.match-horizon"] = "OneMonth",
                ["handball-asb.preferences.home-view"] = "Calendrier",
                ["handball-asb.preferences.past-rdv-visibility"] = "NextDay",
                ["handball-asb.preferences.theme"] = "Light",
                ["handball-asb.preferences.stats-start-month"] = "2026-10",
            },
            storage.Values);
    }

    [Fact]
    public void SansValeurEnregistreeRetourneLesDefauts()
    {
        // Arrange
        var preferences = new DevicePreferences(new InMemoryDeviceStorage());

        // Act
        var read = (preferences.MatchHorizon, preferences.HomeView, preferences.PastRdvVisibility, preferences.Theme, preferences.StatsStartMonth);

        // Assert
        Assert.Equal(
            (MatchDisplayHorizon.OneMonth, HomeViewPreference.Trainings, PastRdvVisibilityPreference.NextDay, ThemePreference.Auto, (string?)null),
            read);
    }

    [Fact]
    public void ValeurInconnueRetombeSurLeDefaut()
    {
        // Arrange
        var storage = new InMemoryDeviceStorage();
        storage.Values["handball-asb.preferences.theme"] = "Sepia";
        var preferences = new DevicePreferences(storage);

        // Act
        var theme = preferences.Theme;

        // Assert
        Assert.Equal(ThemePreference.Auto, theme);
    }

    [Fact]
    public void MoisDeDepartNulEnregistreLaChaineVide()
    {
        // Arrange
        var storage = new InMemoryDeviceStorage();
        var preferences = new DevicePreferences(storage);

        // Act
        preferences.StatsStartMonth = null;

        // Assert
        Assert.Equal(string.Empty, storage.Values["handball-asb.preferences.stats-start-month"]);
    }
}

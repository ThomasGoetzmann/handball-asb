using HandballAsb.Web.Matches;
using HandballAsb.Web.Home;
using HandballAsb.Web.Models;
using HandballAsb.Web.Theme;

namespace HandballAsb.Web.Device;

/// <summary>
/// Préférences d'affichage propres à l'appareil (Préférences ⚙), sans table en base.
/// Seul endroit qui connaît les clés de stockage et les valeurs par défaut.
/// Les clés et le format (<c>Enum.ToString()</c>) sont figés : les changer réinitialiserait
/// les préférences déjà enregistrées par les Utilisateurs.
/// </summary>
public sealed class DevicePreferences
{
    private const string MatchHorizonKey = "handball-asb.preferences.match-horizon";
    private const string HomeViewKey = "handball-asb.preferences.home-view";
    private const string PastRdvVisibilityKey = "handball-asb.preferences.past-rdv-visibility";
    private const string ThemeKey = "handball-asb.preferences.theme";

    // Aussi lue par index.html (avant le démarrage de l'app, pour charger la bonne feuille de style) :
    // la clé et la valeur "Arrondi" y sont écrites en dur.
    private const string StyleKey = "handball-asb.preferences.style";
    private const string StatsStartMonthKey = "handball-asb.preferences.stats-start-month";

    private readonly IDeviceStorage _storage;

    public DevicePreferences(IDeviceStorage storage)
    {
        _storage = storage;
    }

    /// <summary>1 mois par défaut (issue #6).</summary>
    public MatchDisplayHorizon MatchHorizon
    {
        get => GetEnum(MatchHorizonKey, MatchDisplayHorizon.OneMonth);
        set => SetEnum(MatchHorizonKey, value);
    }

    /// <summary>Entraînement par défaut (issue #70).</summary>
    public HomeViewPreference HomeView
    {
        get => GetEnum(HomeViewKey, HomeViewPreference.Trainings);
        set => SetEnum(HomeViewKey, value);
    }

    /// <summary>« Dès le lendemain » par défaut (issue #137).</summary>
    public PastRdvVisibilityPreference PastRdvVisibility
    {
        get => GetEnum(PastRdvVisibilityKey, PastRdvVisibilityPreference.NextDay);
        set => SetEnum(PastRdvVisibilityKey, value);
    }

    /// <summary>Auto par défaut : suit la préférence système (issue #109).</summary>
    public ThemePreference Theme
    {
        get => GetEnum(ThemeKey, ThemePreference.Auto);
        set => SetEnum(ThemeKey, value);
    }

    /// <summary>Noël par défaut (saison des fêtes) ; « Classique » (Rectangulaire) se choisit dans les Préférences.</summary>
    public StylePreference Style
    {
        get => GetEnum(StyleKey, StylePreference.Noel);
        set => SetEnum(StyleKey, value);
    }

    /// <summary>
    /// <c>null</c> tant qu'aucun choix n'est enregistré ; chaîne vide = « Début de saison » choisi
    /// explicitement ; sinon <c>yyyy-MM</c>. Voir <see cref="Season.ResolveStatsStartMonth"/>.
    /// Affecter <c>null</c> enregistre la chaîne vide.
    /// </summary>
    public string? StatsStartMonth
    {
        get => _storage.Get(StatsStartMonthKey);
        set => _storage.Set(StatsStartMonthKey, value ?? string.Empty);
    }

    private T GetEnum<T>(string key, T defaultValue) where T : struct, Enum =>
        Enum.TryParse<T>(_storage.Get(key), out var value) ? value : defaultValue;

    private void SetEnum<T>(string key, T value) where T : struct, Enum => _storage.Set(key, value.ToString());
}

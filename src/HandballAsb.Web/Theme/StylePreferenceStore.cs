using HandballAsb.Web.Device;
using Microsoft.JSInterop;

namespace HandballAsb.Web.Theme;

/// <summary>
/// Persiste le style Rectangulaire/Arrondi (Préférences ⚙) via <see cref="DevicePreferences"/> et
/// l'applique au document en basculant les feuilles de style, ce qui demande
/// <see cref="IJSInProcessRuntime"/>. Même modèle que <see cref="ThemePreferenceStore"/>.
/// </summary>
public sealed class StylePreferenceStore
{
    private readonly DevicePreferences _preferences;
    private readonly IJSInProcessRuntime _jsRuntime;

    public StylePreferenceStore(DevicePreferences preferences, IJSInProcessRuntime jsRuntime)
    {
        _preferences = preferences;
        _jsRuntime = jsRuntime;
    }

    public StylePreference Load() => _preferences.Style;

    public void Save(StylePreference style)
    {
        _preferences.Style = style;
        ApplyToDocument(style);
    }

    /// <summary>
    /// Appelle <c>applyAppStyle</c> (index.html), qui pointe les deux &lt;link&gt; theme/app vers
    /// les fichiers du style choisi. index.html l'applique déjà au chargement à partir du même
    /// localStorage : seul un changement depuis les Préférences passe par ici.
    /// </summary>
    public void ApplyToDocument(StylePreference style)
    {
        try
        {
            _jsRuntime.InvokeVoid("applyAppStyle", style.ToString().ToLowerInvariant());
        }
        catch (JSException)
        {
            // Le style déjà chargé reste appliqué.
        }
    }
}

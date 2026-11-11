using HandballAsb.Web.Device;
using Microsoft.JSInterop;

namespace HandballAsb.Web.Theme;

/// <summary>
/// Persiste le thème clair/sombre (Préférences ⚙, issue #45) via <see cref="DevicePreferences"/>
/// et l'applique au document, ce qui demande <see cref="IJSInProcessRuntime"/>.
/// </summary>
public sealed class ThemePreferenceStore
{
    private readonly DevicePreferences _preferences;
    private readonly IJSInProcessRuntime _jsRuntime;

    public ThemePreferenceStore(DevicePreferences preferences, IJSInProcessRuntime jsRuntime)
    {
        _preferences = preferences;
        _jsRuntime = jsRuntime;
    }

    public ThemePreference Load() => _preferences.Theme;

    public void Save(ThemePreference theme)
    {
        _preferences.Theme = theme;
        ApplyToDocument(theme);
    }

    /// <summary>
    /// Pose data-theme sur &lt;html&gt; (theme.css bascule dessus, issue #6) — à appeler aussi au
    /// chargement pour un thème déjà enregistré, pas seulement lors d'un changement. Auto retire
    /// l'attribut plutôt que d'en poser un : theme.css suit alors prefers-color-scheme (#109),
    /// sans JS pour réagir à un changement en cours de session, la media query CSS s'en charge.
    /// </summary>
    public void ApplyToDocument(ThemePreference theme)
    {
        try
        {
            if (theme == ThemePreference.Auto)
            {
                _jsRuntime.InvokeVoid("document.documentElement.removeAttribute", "data-theme");
            }
            else
            {
                _jsRuntime.InvokeVoid("document.documentElement.setAttribute", "data-theme", theme.ToString().ToLowerInvariant());
            }
        }
        catch (JSException)
        {
            // Le thème du système (prefers-color-scheme) reste appliqué.
        }
    }
}

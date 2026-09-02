using Microsoft.JSInterop;

namespace HandballAsb.Web.Theme;

/// <summary>
/// Persiste le thème clair/sombre (Préférences ⚙, issue #45) en localStorage — même approche que
/// <see cref="Matches.MatchHorizonPreferenceStore"/> : <see cref="IJSInProcessRuntime"/> pour un
/// accès synchrone, disponible seulement en Blazor WebAssembly.
/// </summary>
public sealed class ThemePreferenceStore
{
    private const string StorageKey = "handball-asb.preferences.theme";

    private readonly IJSInProcessRuntime _jsRuntime;

    public ThemePreferenceStore(IJSInProcessRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    /// <summary>
    /// Auto par défaut tant qu'aucun choix n'a encore été enregistré (suit la préférence système,
    /// issue #109 ; revient sur l'écart explicite de la v1, issue #45).
    /// </summary>
    public ThemePreference Load()
    {
        var raw = _jsRuntime.Invoke<string?>("localStorage.getItem", StorageKey);
        return Enum.TryParse<ThemePreference>(raw, out var theme) ? theme : ThemePreference.Auto;
    }

    public void Save(ThemePreference theme)
    {
        _jsRuntime.InvokeVoid("localStorage.setItem", StorageKey, theme.ToString());
        ApplyToDocument(theme);
    }

    /// <summary>
    /// Pose data-theme sur &lt;html&gt; (theme.css bascule dessus, spec §7.2) — à appeler aussi au
    /// chargement pour un thème déjà enregistré, pas seulement lors d'un changement. Auto retire
    /// l'attribut plutôt que d'en poser un : theme.css suit alors prefers-color-scheme (#109),
    /// sans JS pour réagir à un changement en cours de session, la media query CSS s'en charge.
    /// </summary>
    public void ApplyToDocument(ThemePreference theme)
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
}

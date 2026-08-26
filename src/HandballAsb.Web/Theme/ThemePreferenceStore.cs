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
    /// Clair par défaut tant qu'aucun choix n'a encore été enregistré — pas de suivi de la
    /// préférence système (v1, cf. issue #45 : pas tranché comme un enjeu de conception).
    /// </summary>
    public ThemePreference Load()
    {
        var raw = _jsRuntime.Invoke<string?>("localStorage.getItem", StorageKey);
        return Enum.TryParse<ThemePreference>(raw, out var theme) ? theme : ThemePreference.Light;
    }

    public void Save(ThemePreference theme)
    {
        _jsRuntime.InvokeVoid("localStorage.setItem", StorageKey, theme.ToString());
        ApplyToDocument(theme);
    }

    /// <summary>
    /// Pose data-theme sur &lt;html&gt; (theme.css bascule dessus, spec §7.2) — à appeler aussi au
    /// chargement pour un thème sombre déjà enregistré, pas seulement lors d'un changement.
    /// </summary>
    public void ApplyToDocument(ThemePreference theme) =>
        _jsRuntime.InvokeVoid("document.documentElement.setAttribute", "data-theme", theme.ToString().ToLowerInvariant());
}

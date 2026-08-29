using Microsoft.JSInterop;

namespace HandballAsb.Web.Home;

/// <summary>
/// Persiste la page d'accueil par défaut (Préférences ⚙, issue #77) en localStorage — même approche
/// que <see cref="Matches.MatchHorizonPreferenceStore"/> : <see cref="IJSInProcessRuntime"/> pour un
/// accès synchrone, disponible seulement en Blazor WebAssembly.
/// </summary>
public sealed class HomeViewPreferenceStore
{
    private const string StorageKey = "handball-asb.preferences.home-view";

    private readonly IJSInProcessRuntime _jsRuntime;

    public HomeViewPreferenceStore(IJSInProcessRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    /// <summary>
    /// Entraînement par défaut (issue #70) tant qu'aucun choix n'a encore été enregistré — reproduit
    /// le comportement en dur d'avant cette préférence.
    /// </summary>
    public HomeViewPreference Load()
    {
        var raw = _jsRuntime.Invoke<string?>("localStorage.getItem", StorageKey);
        return Enum.TryParse<HomeViewPreference>(raw, out var homeView) ? homeView : HomeViewPreference.Trainings;
    }

    public void Save(HomeViewPreference homeView) =>
        _jsRuntime.InvokeVoid("localStorage.setItem", StorageKey, homeView.ToString());
}

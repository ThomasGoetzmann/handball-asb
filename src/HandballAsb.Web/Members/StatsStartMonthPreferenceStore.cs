using Microsoft.JSInterop;

namespace HandballAsb.Web.Members;

/// <summary>
/// Persiste le mois de départ du filtre Statistiques en localStorage — même approche que
/// <see cref="Home.HomeViewPreferenceStore"/> : <see cref="IJSInProcessRuntime"/> pour un accès
/// synchrone, disponible seulement en Blazor WebAssembly.
/// </summary>
public sealed class StatsStartMonthPreferenceStore
{
    private const string StorageKey = "handball-asb.preferences.stats-start-month";

    private readonly IJSInProcessRuntime _jsRuntime;

    public StatsStartMonthPreferenceStore(IJSInProcessRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    /// <summary>
    /// <c>null</c> tant qu'aucun choix n'est enregistré ; chaîne vide = « Début de saison » choisi
    /// explicitement ; sinon <c>yyyy-MM</c>. Voir <see cref="Models.Season.ResolveStatsStartMonth"/>.
    /// </summary>
    public string? Load() => _jsRuntime.Invoke<string?>("localStorage.getItem", StorageKey);

    public void Save(string value) => _jsRuntime.InvokeVoid("localStorage.setItem", StorageKey, value);
}

using HandballAsb.Web.Models;
using Microsoft.JSInterop;

namespace HandballAsb.Web.Rdv;

/// <summary>
/// Persiste la préférence « Cacher les rdv passés » (Préférences ⚙, issue #137) en localStorage —
/// commune aux écrans Match et Entraînement, comme <see cref="Models.RdvVisibility"/>. Même
/// approche que <see cref="Matches.MatchHorizonPreferenceStore"/> : <see cref="IJSInProcessRuntime"/>
/// pour un accès synchrone, disponible seulement en Blazor WebAssembly.
/// </summary>
public sealed class PastRdvVisibilityPreferenceStore
{
    private const string StorageKey = "handball-asb.preferences.past-rdv-visibility";

    private readonly IJSInProcessRuntime _jsRuntime;

    public PastRdvVisibilityPreferenceStore(IJSInProcessRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    /// <summary>« Dès le lendemain » par défaut (issue #137) tant qu'aucun choix n'a encore été enregistré.</summary>
    public PastRdvVisibilityPreference Load()
    {
        var raw = _jsRuntime.Invoke<string?>("localStorage.getItem", StorageKey);
        return Enum.TryParse<PastRdvVisibilityPreference>(raw, out var preference) ? preference : PastRdvVisibilityPreference.NextDay;
    }

    public void Save(PastRdvVisibilityPreference preference) =>
        _jsRuntime.InvokeVoid("localStorage.setItem", StorageKey, preference.ToString());
}

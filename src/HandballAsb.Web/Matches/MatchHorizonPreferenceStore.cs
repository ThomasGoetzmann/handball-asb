using Microsoft.JSInterop;

namespace HandballAsb.Web.Matches;

/// <summary>
/// Persiste l'horizon d'affichage des Matchs (Préférences ⚙, spec §7.1) en localStorage —
/// préférence purement client, pas de table dédiée en base, applicable à tout Utilisateur.
/// Même approche que <see cref="Auth.BrowserSessionPersistence"/> : <see cref="IJSInProcessRuntime"/>
/// pour un accès synchrone, disponible seulement en Blazor WebAssembly.
/// </summary>
public sealed class MatchHorizonPreferenceStore
{
    private const string StorageKey = "handball-asb.preferences.match-horizon";

    private readonly IJSInProcessRuntime _jsRuntime;

    public MatchHorizonPreferenceStore(IJSInProcessRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    /// <summary>1 mois par défaut (spec §7.1) tant qu'aucun choix n'a encore été enregistré.</summary>
    public MatchDisplayHorizon Load()
    {
        var raw = _jsRuntime.Invoke<string?>("localStorage.getItem", StorageKey);
        return Enum.TryParse<MatchDisplayHorizon>(raw, out var horizon) ? horizon : MatchDisplayHorizon.OneMonth;
    }

    public void Save(MatchDisplayHorizon horizon) =>
        _jsRuntime.InvokeVoid("localStorage.setItem", StorageKey, horizon.ToString());
}

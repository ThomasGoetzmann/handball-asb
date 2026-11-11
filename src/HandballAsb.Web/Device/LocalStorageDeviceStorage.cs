using Microsoft.JSInterop;

namespace HandballAsb.Web.Device;

/// <summary>
/// Stockage sur <c>localStorage</c> : <see cref="IJSInProcessRuntime"/> pour un accès synchrone,
/// disponible seulement en Blazor WebAssembly.
/// Un <c>localStorage</c> bloqué (stockage désactivé, quota plein) se comporte comme un stockage vide.
/// </summary>
public sealed class LocalStorageDeviceStorage : IDeviceStorage
{
    private readonly IJSInProcessRuntime _jsRuntime;

    public LocalStorageDeviceStorage(IJSInProcessRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    public string? Get(string key)
    {
        try
        {
            return _jsRuntime.Invoke<string?>("localStorage.getItem", key);
        }
        catch (JSException)
        {
            return null;
        }
    }

    public void Set(string key, string value)
    {
        try
        {
            _jsRuntime.InvokeVoid("localStorage.setItem", key, value);
        }
        catch (JSException)
        {
            // Rien d'enregistré : la valeur par défaut s'appliquera au prochain chargement.
        }
    }
}

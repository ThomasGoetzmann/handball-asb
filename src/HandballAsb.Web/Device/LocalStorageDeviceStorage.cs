using Microsoft.JSInterop;

namespace HandballAsb.Web.Device;

/// <summary>
/// Stockage sur <c>localStorage</c> : <see cref="IJSInProcessRuntime"/> pour un accès synchrone,
/// disponible seulement en Blazor WebAssembly.
/// </summary>
public sealed class LocalStorageDeviceStorage : IDeviceStorage
{
    private readonly IJSInProcessRuntime _jsRuntime;

    public LocalStorageDeviceStorage(IJSInProcessRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    public string? Get(string key) => _jsRuntime.Invoke<string?>("localStorage.getItem", key);

    public void Set(string key, string value) => _jsRuntime.InvokeVoid("localStorage.setItem", key, value);
}

using Microsoft.JSInterop;

namespace HandballAsb.Web.AppVersion;

/// <summary>
/// Wrapper C# autour de <c>wwwroot/js/app-update-interop.js</c> :
/// détection et activation d'une nouvelle version du service worker (issue #210).
/// </summary>
public sealed class AppUpdateInterop : IAsyncDisposable
{
    private readonly IJSRuntime _jsRuntime;
    private IJSObjectReference? _module;

    public AppUpdateInterop(IJSRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    private async ValueTask<IJSObjectReference> GetModuleAsync()
    {
        _module ??= await _jsRuntime.InvokeAsync<IJSObjectReference>("import", "./js/app-update-interop.js");
        return _module;
    }

    /// <summary><see langword="null"/> sans service worker, sinon indique si une nouvelle version attend.</summary>
    public async Task<bool?> CheckForUpdateAsync()
    {
        var module = await GetModuleAsync();
        return await module.InvokeAsync<bool?>("checkForUpdate");
    }

    /// <summary>Active la nouvelle version et recharge l'app (le navigateur quitte la page).</summary>
    public async Task ApplyUpdateAsync()
    {
        var module = await GetModuleAsync();
        await module.InvokeVoidAsync("applyUpdate");
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            await _module.DisposeAsync();
        }
    }
}

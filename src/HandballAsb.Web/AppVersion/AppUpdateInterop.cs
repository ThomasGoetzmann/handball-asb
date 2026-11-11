using HandballAsb.Web.Interop;
using Microsoft.JSInterop;

namespace HandballAsb.Web.AppVersion;

/// <summary>
/// Wrapper C# autour de <c>wwwroot/js/app-update-interop.js</c> :
/// détection et activation d'une nouvelle version du service worker (issue #210).
/// </summary>
public sealed class AppUpdateInterop : IAsyncDisposable
{
    private const string ModulePath = "./js/app-update-interop.js";

    private readonly IJSRuntime _jsRuntime;
    private IJSObjectReference? _module;

    public AppUpdateInterop(IJSRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    private async ValueTask<IJSObjectReference> GetModuleAsync()
    {
        try
        {
            _module ??= await _jsRuntime.InvokeAsync<IJSObjectReference>("import", ModulePath);
            return _module;
        }
        catch (JSException ex)
        {
            throw new BrowserInteropException($"import {ModulePath}", ex);
        }
    }

    /// <summary>
    /// <see langword="null"/> sans service worker ou si la vérification échoue,
    /// sinon indique si une nouvelle version attend.
    /// </summary>
    public async Task<bool?> CheckForUpdateAsync()
    {
        var module = await GetModuleAsync();
        try
        {
            return await module.InvokeAsync<bool?>("checkForUpdate");
        }
        catch (JSException)
        {
            // Hors ligne : registration.update() échoue, ce n'est pas un cas exceptionnel.
            return null;
        }
    }

    /// <summary>Active la nouvelle version et recharge l'app (le navigateur quitte la page).</summary>
    public async Task ApplyUpdateAsync()
    {
        var module = await GetModuleAsync();
        try
        {
            await module.InvokeVoidAsync("applyUpdate");
        }
        catch (JSException ex)
        {
            throw new BrowserInteropException("applyUpdate", ex);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            await _module.DisposeAsync();
        }
    }
}

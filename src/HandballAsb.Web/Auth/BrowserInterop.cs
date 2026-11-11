using HandballAsb.Web.Interop;
using Microsoft.JSInterop;

namespace HandballAsb.Web.Auth;

/// <summary>
/// Wrapper C# autour de <c>wwwroot/js/browser-interop.js</c> :
/// lit et nettoie l'URL à la réception du lien magique (issue #8).
/// La persistance de session est gérée à part, en synchrone, par <see cref="BrowserSessionPersistence"/>.
/// </summary>
public sealed class BrowserInterop : IAsyncDisposable
{
    private const string ModulePath = "./js/browser-interop.js";

    private readonly IJSRuntime _jsRuntime;
    private IJSObjectReference? _module;

    public BrowserInterop(IJSRuntime jsRuntime)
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

    public async Task<string> GetCurrentUrlAsync()
    {
        var module = await GetModuleAsync();
        try
        {
            return await module.InvokeAsync<string>("getCurrentUrl");
        }
        catch (JSException ex)
        {
            throw new BrowserInteropException("getCurrentUrl", ex);
        }
    }

    public async Task<string> GetOriginAsync()
    {
        var module = await GetModuleAsync();
        try
        {
            return await module.InvokeAsync<string>("getOrigin");
        }
        catch (JSException ex)
        {
            throw new BrowserInteropException("getOrigin", ex);
        }
    }

    public async Task ClearUrlFragmentAsync()
    {
        var module = await GetModuleAsync();
        try
        {
            await module.InvokeVoidAsync("clearUrlFragment");
        }
        catch (JSException ex)
        {
            throw new BrowserInteropException("clearUrlFragment", ex);
        }
    }

    /// <summary>
    /// Copie dans le presse-papier via l'API navigateur standard.
    /// Pas besoin de module JS : <c>navigator.clipboard.writeText</c> est une fonction globale.
    /// Retourne <see langword="false"/> si le navigateur refuse (permission, page non sécurisée).
    /// </summary>
    public async Task<bool> CopyToClipboardAsync(string text)
    {
        try
        {
            await _jsRuntime.InvokeVoidAsync("navigator.clipboard.writeText", text);
            return true;
        }
        catch (JSException)
        {
            return false;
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

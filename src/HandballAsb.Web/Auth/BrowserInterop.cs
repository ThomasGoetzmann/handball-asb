using Microsoft.JSInterop;

namespace HandballAsb.Web.Auth;

/// <summary>
/// Wrapper C# autour de <c>wwwroot/js/browser-interop.js</c> — lecture/nettoyage de l'URL à
/// la réception du lien magique (spec §5.2). La persistance de session (localStorage) est
/// gérée séparément, en synchrone, par <see cref="BrowserSessionPersistence"/>.
/// </summary>
public sealed class BrowserInterop : IAsyncDisposable
{
    private readonly IJSRuntime _jsRuntime;
    private IJSObjectReference? _module;

    public BrowserInterop(IJSRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    private async ValueTask<IJSObjectReference> GetModuleAsync()
    {
        _module ??= await _jsRuntime.InvokeAsync<IJSObjectReference>("import", "./js/browser-interop.js");
        return _module;
    }

    public async Task<string> GetCurrentUrlAsync()
    {
        var module = await GetModuleAsync();
        return await module.InvokeAsync<string>("getCurrentUrl");
    }

    public async Task<string> GetOriginAsync()
    {
        var module = await GetModuleAsync();
        return await module.InvokeAsync<string>("getOrigin");
    }

    public async Task ClearUrlFragmentAsync()
    {
        var module = await GetModuleAsync();
        await module.InvokeVoidAsync("clearUrlFragment");
    }

    /// <summary>
    /// Copie dans le presse-papier via l'API navigateur standard (pas de module JS nécessaire,
    /// <c>navigator.clipboard.writeText</c> est une fonction globale résolvable directement).
    /// </summary>
    public ValueTask CopyToClipboardAsync(string text) =>
        _jsRuntime.InvokeVoidAsync("navigator.clipboard.writeText", text);

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            await _module.DisposeAsync();
        }
    }
}

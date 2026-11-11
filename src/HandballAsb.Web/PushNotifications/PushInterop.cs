using HandballAsb.Web.Interop;
using Microsoft.JSInterop;

namespace HandballAsb.Web.PushNotifications;

/// <summary>Capacités du navigateur pour le Web Push (issue #101), lues via <see cref="PushInterop"/>.</summary>
public sealed record PushCapabilities(bool HasServiceWorker, bool HasPushManager, string NotificationPermission);

/// <summary>Abonnement Web Push brut renvoyé par le navigateur (issue #101).</summary>
public sealed record BrowserPushSubscription(string Endpoint, string P256dh, string Auth);

/// <summary>
/// Wrapper C# autour de <c>wwwroot/js/push-interop.js</c> : capacités du navigateur et
/// abonnement au Web Push standard (issue #101).
/// </summary>
public sealed class PushInterop : IAsyncDisposable
{
    private const string ModulePath = "./js/push-interop.js";

    private readonly IJSRuntime _jsRuntime;
    private IJSObjectReference? _module;

    public PushInterop(IJSRuntime jsRuntime)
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

    /// <summary>Un navigateur dont les API Web Push sont en erreur est traité comme sans Web Push.</summary>
    public async Task<PushCapabilities> GetCapabilitiesAsync()
    {
        var module = await GetModuleAsync();
        try
        {
            return await module.InvokeAsync<PushCapabilities>("getCapabilities");
        }
        catch (JSException)
        {
            return new PushCapabilities(HasServiceWorker: false, HasPushManager: false, NotificationPermission: "default");
        }
    }

    /// <summary>Un abonnement illisible est traité comme absent : le bouton propose de s'abonner.</summary>
    public async Task<BrowserPushSubscription?> GetExistingSubscriptionAsync()
    {
        var module = await GetModuleAsync();
        try
        {
            return await module.InvokeAsync<BrowserPushSubscription?>("getExistingSubscription");
        }
        catch (JSException)
        {
            return null;
        }
    }

    public async Task<BrowserPushSubscription?> SubscribeAsync(string vapidPublicKey)
    {
        var module = await GetModuleAsync();
        try
        {
            return await module.InvokeAsync<BrowserPushSubscription?>("subscribe", vapidPublicKey);
        }
        catch (JSException ex)
        {
            throw new BrowserInteropException("subscribe", ex);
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

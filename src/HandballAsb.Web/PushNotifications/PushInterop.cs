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
    private readonly IJSRuntime _jsRuntime;
    private IJSObjectReference? _module;

    public PushInterop(IJSRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    private async ValueTask<IJSObjectReference> GetModuleAsync()
    {
        _module ??= await _jsRuntime.InvokeAsync<IJSObjectReference>("import", "./js/push-interop.js");
        return _module;
    }

    public async Task<PushCapabilities> GetCapabilitiesAsync()
    {
        var module = await GetModuleAsync();
        return await module.InvokeAsync<PushCapabilities>("getCapabilities");
    }

    public async Task<BrowserPushSubscription?> GetExistingSubscriptionAsync()
    {
        var module = await GetModuleAsync();
        return await module.InvokeAsync<BrowserPushSubscription?>("getExistingSubscription");
    }

    public async Task<BrowserPushSubscription?> SubscribeAsync(string vapidPublicKey)
    {
        var module = await GetModuleAsync();
        return await module.InvokeAsync<BrowserPushSubscription?>("subscribe", vapidPublicKey);
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            await _module.DisposeAsync();
        }
    }
}

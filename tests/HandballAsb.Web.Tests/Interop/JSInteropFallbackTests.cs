using Bunit;
using HandballAsb.Web.AppVersion;
using HandballAsb.Web.Auth;
using HandballAsb.Web.Device;
using HandballAsb.Web.Interop;
using HandballAsb.Web.PushNotifications;
using HandballAsb.Web.Theme;
using Microsoft.JSInterop;

namespace HandballAsb.Web.Tests.Interop;

/// <summary>
/// Repli des wrappers JS quand le navigateur lève une erreur (analyseur BL0016, .NET 11) :
/// valeur par défaut là où elle a un sens, sinon <see cref="BrowserInteropException"/> qui nomme l'appel.
/// </summary>
public sealed class JSInteropFallbackTests : IDisposable
{
    private static readonly JSException Blocked = new("SecurityError: The operation is insecure.");

    private readonly BunitContext _context = new();

    private IJSInProcessRuntime JSRuntime => (IJSInProcessRuntime)_context.JSInterop.JSRuntime;

    public void Dispose() => _context.Dispose();

    [Fact]
    public void StockageBloque_LectureRenvoieNull()
    {
        // Arrange
        _context.JSInterop.Setup<string?>("localStorage.getItem", "cle").SetException(Blocked);
        var storage = new LocalStorageDeviceStorage(JSRuntime);

        // Act
        var value = storage.Get("cle");

        // Assert
        Assert.Null(value);
    }

    [Fact]
    public void StockageBloque_EcritureIgnoree()
    {
        // Arrange
        _context.JSInterop.SetupVoid("localStorage.setItem", "cle", "valeur").SetException(Blocked);
        var storage = new LocalStorageDeviceStorage(JSRuntime);

        // Act
        var exception = Record.Exception(() => storage.Set("cle", "valeur"));

        // Assert
        Assert.Null(exception);
    }

    [Fact]
    public void StockageBloque_AucuneSessionChargeeEtAucuneErreur()
    {
        // Arrange
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _context.JSInterop.Setup<string?>("localStorage.getItem", _ => true).SetException(Blocked);
        _context.JSInterop.SetupVoid("localStorage.setItem", _ => true).SetException(Blocked);
        _context.JSInterop.SetupVoid("localStorage.removeItem", _ => true).SetException(Blocked);
        var persistence = new BrowserSessionPersistence(JSRuntime);

        // Act
        var exception = Record.Exception(() =>
        {
            persistence.SaveSession(new Supabase.Gotrue.Session());
            persistence.DestroySession();
        });
        var session = persistence.LoadSession();

        // Assert
        Assert.Multiple(
            () => Assert.Null(exception),
            () => Assert.Null(session));
    }

    [Fact]
    public void StockageBloque_BandeauPushToujoursPropose()
    {
        // Arrange
        _context.JSInterop.Setup<string?>("localStorage.getItem", _ => true).SetException(Blocked);
        _context.JSInterop.SetupVoid("localStorage.setItem", _ => true).SetException(Blocked);
        var store = new PushNotificationBannerDismissStore(JSRuntime);

        // Act
        store.RecordDismiss();
        var shouldShow = store.ShouldShow();

        // Assert
        Assert.True(shouldShow);
    }

    [Fact]
    public void DocumentInaccessible_ThemeIgnoreSansErreur()
    {
        // Arrange
        _context.JSInterop.SetupVoid("document.documentElement.setAttribute", _ => true).SetException(Blocked);
        var store = new ThemePreferenceStore(new DevicePreferences(new Tests.Device.InMemoryDeviceStorage()), JSRuntime);

        // Act
        var exception = Record.Exception(() => store.ApplyToDocument(ThemePreference.Dark));

        // Assert
        Assert.Null(exception);
    }

    [Fact]
    public void DocumentInaccessible_StyleIgnoreSansErreur()
    {
        // Arrange
        _context.JSInterop.SetupVoid("applyAppStyle", _ => true).SetException(Blocked);
        var store = new StylePreferenceStore(new DevicePreferences(new Tests.Device.InMemoryDeviceStorage()), JSRuntime);

        // Act
        var exception = Record.Exception(() => store.ApplyToDocument(StylePreference.Arrondi));

        // Assert
        Assert.Null(exception);
    }

    [Fact]
    public async Task PressePapierRefuse_RenvoieFalse()
    {
        // Arrange
        _context.JSInterop.SetupVoid("navigator.clipboard.writeText", "texte").SetException(Blocked);
        var interop = new BrowserInterop(JSRuntime);

        // Act
        var copied = await interop.CopyToClipboardAsync("texte");

        // Assert
        Assert.False(copied);
    }

    [Fact]
    public async Task PressePapierAccepte_RenvoieTrue()
    {
        // Arrange
        _context.JSInterop.SetupVoid("navigator.clipboard.writeText", "texte").SetVoidResult();
        var interop = new BrowserInterop(JSRuntime);

        // Act
        var copied = await interop.CopyToClipboardAsync("texte");

        // Assert
        Assert.True(copied);
    }

    [Fact]
    public async Task ModuleIntrouvable_ErreurNommeLImport()
    {
        // Arrange
        var interop = new BrowserInterop(new ThrowingJSRuntime());

        // Act
        var exception = await Assert.ThrowsAsync<BrowserInteropException>(interop.GetOriginAsync);

        // Assert
        Assert.Equal("import ./js/browser-interop.js", exception.Call);
    }

    [Fact]
    public async Task OrigineIllisible_ErreurNommeLAppel()
    {
        // Arrange
        _context.JSInterop.SetupModule("./js/browser-interop.js").Setup<string>("getOrigin").SetException(Blocked);
        var interop = new BrowserInterop(JSRuntime);

        // Act
        var exception = await Assert.ThrowsAsync<BrowserInteropException>(interop.GetOriginAsync);

        // Assert
        Assert.Equal("getOrigin", exception.Call);
    }

    [Fact]
    public async Task UrlCouranteIllisible_ErreurNommeLAppel()
    {
        // Arrange
        _context.JSInterop.SetupModule("./js/browser-interop.js").Setup<string>("getCurrentUrl").SetException(Blocked);
        var interop = new BrowserInterop(JSRuntime);

        // Act
        var exception = await Assert.ThrowsAsync<BrowserInteropException>(interop.GetCurrentUrlAsync);

        // Assert
        Assert.Equal("getCurrentUrl", exception.Call);
    }

    [Fact]
    public async Task NettoyageDeLUrlEnErreur_ErreurNommeLAppel()
    {
        // Arrange
        _context.JSInterop.SetupModule("./js/browser-interop.js").SetupVoid("clearUrlFragment").SetException(Blocked);
        var interop = new BrowserInterop(JSRuntime);

        // Act
        var exception = await Assert.ThrowsAsync<BrowserInteropException>(interop.ClearUrlFragmentAsync);

        // Assert
        Assert.Equal("clearUrlFragment", exception.Call);
    }

    [Fact]
    public async Task ApiPushEnErreur_NavigateurSansWebPush()
    {
        // Arrange
        _context.JSInterop.SetupModule("./js/push-interop.js").Setup<PushCapabilities>("getCapabilities").SetException(Blocked);
        var interop = new PushInterop(JSRuntime);

        // Act
        var capabilities = await interop.GetCapabilitiesAsync();

        // Assert
        Assert.Equal(new PushCapabilities(HasServiceWorker: false, HasPushManager: false, NotificationPermission: "default"), capabilities);
    }

    [Fact]
    public async Task AbonnementIllisible_TraiteCommeAbsent()
    {
        // Arrange
        _context.JSInterop.SetupModule("./js/push-interop.js").Setup<BrowserPushSubscription?>("getExistingSubscription").SetException(Blocked);
        var interop = new PushInterop(JSRuntime);

        // Act
        var subscription = await interop.GetExistingSubscriptionAsync();

        // Assert
        Assert.Null(subscription);
    }

    [Fact]
    public async Task AbonnementPushEnErreur_ErreurNommeLAppel()
    {
        // Arrange
        _context.JSInterop.SetupModule("./js/push-interop.js").Setup<BrowserPushSubscription?>("subscribe", "cle-vapid").SetException(Blocked);
        var interop = new PushInterop(JSRuntime);

        // Act
        var exception = await Assert.ThrowsAsync<BrowserInteropException>(() => interop.SubscribeAsync("cle-vapid"));

        // Assert
        Assert.Equal("subscribe", exception.Call);
    }

    [Fact]
    public async Task ActivationMiseAJourEnErreur_ErreurNommeLAppel()
    {
        // Arrange
        _context.JSInterop.SetupModule("./js/app-update-interop.js").SetupVoid("applyUpdate").SetException(Blocked);
        var interop = new AppUpdateInterop(JSRuntime);

        // Act
        var exception = await Assert.ThrowsAsync<BrowserInteropException>(interop.ApplyUpdateAsync);

        // Assert
        Assert.Equal("applyUpdate", exception.Call);
    }

    /// <summary>bUnit refuse de faire échouer un <c>import</c> : ce double lève pour tout appel.</summary>
    private sealed class ThrowingJSRuntime : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => throw Blocked;

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => throw Blocked;
    }
}

using HandballAsb.Web;
using HandballAsb.Web.Administration;
using HandballAsb.Web.AppFeatures;
using HandballAsb.Web.AppVersion;
using HandballAsb.Web.Auth;
using HandballAsb.Web.Caching;
using HandballAsb.Web.Calendrier;
using HandballAsb.Web.Home;
using HandballAsb.Web.Matches;
using HandballAsb.Web.Members;
using HandballAsb.Web.Profile;
using HandballAsb.Web.PushNotifications;
using HandballAsb.Web.Rdv;
using HandballAsb.Web.Theme;
using HandballAsb.Web.Trainings;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.JSInterop;
using Supabase;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });

var supabaseUrl = builder.Configuration["Supabase:Url"]
    ?? throw new InvalidOperationException("Configuration manquante : Supabase:Url (wwwroot/appsettings.json).");
var supabaseAnonKey = builder.Configuration["Supabase:AnonKey"]
    ?? throw new InvalidOperationException("Configuration manquante : Supabase:AnonKey (wwwroot/appsettings.json).");

builder.Services.AddScoped(sp =>
{
    // IJSInProcessRuntime : synchrone, disponible seulement en Blazor WebAssembly (jamais Server).
    // Exigé par IGotrueSessionPersistence<Session> — voir BrowserSessionPersistence.
    var jsRuntime = (IJSInProcessRuntime)sp.GetRequiredService<IJSRuntime>();
    var sessionPersistence = new BrowserSessionPersistence(jsRuntime);

    var options = new SupabaseOptions
    {
        AutoRefreshToken = true,
        AutoConnectRealtime = false, // pas de Realtime en v1
        SessionHandler = sessionPersistence,
    };
    return new Client(supabaseUrl, supabaseAnonKey, options);
});

builder.Services.AddScoped<AppVersionService>();
builder.Services.AddScoped<AppFeaturesService>();
builder.Services.AddScoped<BrowserInterop>();
builder.Services.AddScoped<AuthSession>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ReferenceDataCache>();
builder.Services.AddScoped<ReferenceDataService>();
builder.Services.AddScoped<PermissionChecker>();
builder.Services.AddScoped<LoginLinkClient>();
builder.Services.AddScoped<IRdvResponseStore, SupabaseRdvResponseStore>();
builder.Services.AddScoped<RdvResponses>();
builder.Services.AddScoped<TrainingService>();
builder.Services.AddScoped<MatchService>();
builder.Services.AddScoped<CalendrierService>();
builder.Services.AddScoped<CalendrierClipboard>();
builder.Services.AddScoped<MatchSelectionClipboard>();
builder.Services.AddScoped<MembersService>();
builder.Services.AddScoped<CreateUserClient>();
builder.Services.AddScoped<SetUserBlockedClient>();
builder.Services.AddScoped<SeasonAnonymizationClient>();
builder.Services.AddScoped<TriggerScraperClient>();
builder.Services.AddScoped<ScraperRunService>();
builder.Services.AddScoped<ProfileService>();
builder.Services.AddScoped<PushInterop>();
builder.Services.AddScoped(sp =>
{
    var vapidPublicKey = builder.Configuration["Push:VapidPublicKey"]
        ?? throw new InvalidOperationException("Configuration manquante : Push:VapidPublicKey (wwwroot/appsettings.json).");
    return new PushSubscriptionService(sp.GetRequiredService<Client>(), sp.GetRequiredService<PushInterop>(), vapidPublicKey);
});
builder.Services.AddScoped(sp =>
{
    // IJSInProcessRuntime : synchrone, Blazor WebAssembly uniquement — voir MatchHorizonPreferenceStore.
    var jsRuntime = (IJSInProcessRuntime)sp.GetRequiredService<IJSRuntime>();
    return new MatchHorizonPreferenceStore(jsRuntime);
});
builder.Services.AddScoped(sp =>
{
    // IJSInProcessRuntime : synchrone, Blazor WebAssembly uniquement — voir MatchHorizonPreferenceStore.
    var jsRuntime = (IJSInProcessRuntime)sp.GetRequiredService<IJSRuntime>();
    return new ThemePreferenceStore(jsRuntime);
});
builder.Services.AddScoped(sp =>
{
    // IJSInProcessRuntime : synchrone, Blazor WebAssembly uniquement — voir MatchHorizonPreferenceStore.
    var jsRuntime = (IJSInProcessRuntime)sp.GetRequiredService<IJSRuntime>();
    return new HomeViewPreferenceStore(jsRuntime);
});
builder.Services.AddScoped(sp =>
{
    // IJSInProcessRuntime : synchrone, Blazor WebAssembly uniquement — voir MatchHorizonPreferenceStore.
    var jsRuntime = (IJSInProcessRuntime)sp.GetRequiredService<IJSRuntime>();
    return new PastRdvVisibilityPreferenceStore(jsRuntime);
});
builder.Services.AddScoped(sp =>
{
    // IJSInProcessRuntime : synchrone, Blazor WebAssembly uniquement — voir MatchHorizonPreferenceStore.
    var jsRuntime = (IJSInProcessRuntime)sp.GetRequiredService<IJSRuntime>();
    return new PushNotificationBannerDismissStore(jsRuntime);
});
builder.Services.AddScoped(sp =>
{
    // IJSInProcessRuntime : synchrone, Blazor WebAssembly uniquement — voir MatchHorizonPreferenceStore.
    var jsRuntime = (IJSInProcessRuntime)sp.GetRequiredService<IJSRuntime>();
    return new StatsStartMonthPreferenceStore(jsRuntime);
});

await builder.Build().RunAsync();

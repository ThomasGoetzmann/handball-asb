using Bunit;
using Bunit.TestDoubles;
using HandballAsb.Web.AppFeatures;
using HandballAsb.Web.AppVersion;
using HandballAsb.Web.Auth;
using HandballAsb.Web.Caching;
using HandballAsb.Web.Device;
using HandballAsb.Web.EdgeFunctions;
using HandballAsb.Web.Matches;
using HandballAsb.Web.Members;
using HandballAsb.Web.Profile;
using HandballAsb.Web.PushNotifications;
using HandballAsb.Web.Rdv;
using HandballAsb.Web.Tests.Auth;
using HandballAsb.Web.Tests.Device;
using HandballAsb.Web.Tests.EdgeFunctions;
using HandballAsb.Web.Tests.Profile;
using HandballAsb.Web.Tests.Rdv;
using HandballAsb.Web.Theme;
using HandballAsb.Web.Trainings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace HandballAsb.Web.Tests.Ui;

/// <summary>
/// Contexte bUnit commun aux tests de composants : même graphe de services que Program.cs,
/// avec des doubles pour la session, les Permissions, le Profil, le stockage de l'appareil et le HTTP.
/// Les services adossés à Supabase reçoivent un client qui ne pointe vers rien :
/// un test qui déclencherait un vrai appel échouerait, au lieu de toucher une base.
/// </summary>
public abstract class ComponentTestContext : BunitContext
{
    // Port 9 (discard) : rien n'y écoute, un appel échoue tout de suite.
    // Pas de nom de domaine en .invalid : le client Supabase découpe l'hôte et le refuse.
    private const string UnreachableSupabaseUrl = "http://localhost:9";

    // Le client Supabase décode la clé dès sa construction : il lui faut un JWT bien formé.
    // En-tête {"alg":"HS256","typ":"JWT"}, charge utile {"role":"anon"}, signature quelconque.
    private const string FakeAnonKey = "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJyb2xlIjoiYW5vbiJ9.signature";

    internal FakeAuthSession AuthSession { get; } = new();
    internal InMemoryAccessStore AccessStore { get; } = new();
    internal InMemoryDeviceStorage DeviceStorage { get; } = new();
    internal InMemoryProfileStore ProfileStore { get; } = new();

    /// <summary>Module JS de mise à jour de l'app (issue #210), à configurer par test.</summary>
    internal BunitJSModuleInterop AppUpdateModule { get; }

    protected ComponentTestContext()
    {
        // Thème, presse-papier… : appels JS sans valeur de retour utile pour ces tests.
        JSInterop.Mode = JSRuntimeMode.Loose;
        // Le navigateur de test n'expose pas le Web Push : la section Notifications reste masquée.
        JSInterop.SetupModule("./js/push-interop.js")
            .Setup<PushCapabilities>("getCapabilities")
            .SetResult(new PushCapabilities(HasServiceWorker: false, HasPushManager: false, NotificationPermission: "default"));
        AppUpdateModule = JSInterop.SetupModule("./js/app-update-interop.js");

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Supabase:Url"] = UnreachableSupabaseUrl,
                ["Supabase:AnonKey"] = FakeAnonKey,
            })
            .Build();

        Services.AddSingleton<IConfiguration>(configuration);
        Services.AddSingleton(new HttpClient(new NotFoundHttpMessageHandler()) { BaseAddress = new Uri("http://localhost/") });
        Services.AddSingleton(new Supabase.Client(UnreachableSupabaseUrl, FakeAnonKey));
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton<IJSInProcessRuntime>(sp => (IJSInProcessRuntime)sp.GetRequiredService<IJSRuntime>());

        Services.AddSingleton<IAuthSession>(AuthSession);
        Services.AddSingleton<IAccessStore>(AccessStore);
        Services.AddSingleton<IDeviceStorage>(DeviceStorage);
        Services.AddSingleton<IRdvResponseStore>(new InMemoryRdvResponseStore());
        Services.AddSingleton<IProfileStore>(ProfileStore);

        Services.AddScoped<ReferenceDataCache>();
        Services.AddScoped<ReferenceDataService>();
        Services.AddScoped<Access>();
        Services.AddScoped<BrowserInterop>();
        Services.AddScoped<DevicePreferences>();
        Services.AddScoped<HandballAsb.Web.Notices.NoticeStore>();
        Services.AddScoped<ThemePreferenceStore>();
        Services.AddScoped<StylePreferenceStore>();
        Services.AddScoped<PushInterop>();
        Services.AddScoped(sp => new PushSubscriptionService(sp.GetRequiredService<Supabase.Client>(), sp.GetRequiredService<PushInterop>(), "vapid-public-key"));
        Services.AddScoped<AppUpdateInterop>();
        Services.AddScoped<AppVersionService>();
        Services.AddScoped<AppFeaturesService>();
        Services.AddScoped<RdvResponses>();
        Services.AddScoped<RdvListCache<TrainingCardViewModel>>();
        Services.AddScoped<TrainingService>();
        Services.AddScoped<MembersService>();
        Services.AddSingleton<IEdgeFunctions>(new InMemoryEdgeFunctions());
        Services.AddScoped<CreateUserClient>();
        Services.AddScoped<LoginLinkClient>();
        Services.AddScoped<MatchSelectionClipboard>();
        Services.AddScoped<ProfileService>();
    }

    protected BunitNavigationManager Navigation => Services.GetRequiredService<BunitNavigationManager>();

    /// <summary>Connecte un Utilisateur, avec les Permissions et l'Adhésion données.</summary>
    internal void SignIn(bool hasMembership, params string[] permissions)
    {
        AuthSession.Current = new AuthSessionState.Authenticated(Guid.NewGuid(), "test@example.com", "Test", IsAdmin: false);
        AccessStore.HasMembership = hasMembership;
        AccessStore.GrantedPermissions.UnionWith(permissions);
    }
}

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Playwright;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// Démarre le serveur de dev Blazor et un navigateur Chromium une seule fois pour toute la classe de tests
/// (partagés via <c>IClassFixture</c>),
/// contre le Supabase local (`supabase start`) configuré dans wwwroot/appsettings.Development.json — pas de mock.
/// Ces tests exercent donc la vraie désérialisation Postgrest
/// (voir <c>PostgrestDateTimeExtensions</c>), jamais couverte par les tests unitaires purs.
/// </summary>
public sealed class TrainingScreenFixture : IAsyncLifetime
{
    // Public : les tests de l'écran de connexion (état anonyme) y naviguent directement,
    // sans passer par LoginAsync.
    public const string BaseUrl = "http://127.0.0.1:5179";

    // Nombre de Joueurs de l'Équipe SM dans supabase/seed.sql (joueur01..joueur25) : base du
    // compte "sans réponse" des rosters, l'Entraîneur n'y figurant pas.
    public const int SmPlayerCount = 25;

    private static readonly HttpClient Http = new();

    private Process? _devServerProcess;
    private IPlaywright? _playwright;
    private (string Url, string AnonKey) _supabase;

    public IBrowser Browser { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        _supabase = LoadSupabaseConfig();

        // Idempotent : ne re-télécharge rien si déjà présent.
        var installExitCode = Microsoft.Playwright.Program.Main(["install", "chromium"]);
        if (installExitCode != 0)
        {
            throw new InvalidOperationException($"`playwright install chromium` a échoué (code {installExitCode}).");
        }

        StartDevServer();
        await WaitUntilReadyAsync(BaseUrl, TimeSpan.FromSeconds(60));

        _playwright = await Playwright.CreateAsync();
        Browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });

        // LoadUpcomingAsync enchaîne ~8 requêtes REST séquentielles : le délai par défaut de 5s
        // est parfois trop court, en particulier après un rechargement à froid (démarrage WASM).
        Assertions.SetDefaultExpectTimeout(15_000);
    }

    public async ValueTask DisposeAsync()
    {
        // Chaque étape dans son propre try/catch : un échec de l'une ne doit jamais empêcher
        // de tuer le serveur de dev, sous peine de le laisser tourner indéfiniment.
        try
        {
            if (Browser is not null)
            {
                await Browser.CloseAsync();
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"TrainingScreenFixture: fermeture du navigateur en échec — {ex.Message}");
        }

        try
        {
            _playwright?.Dispose();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"TrainingScreenFixture: dispose de Playwright en échec — {ex.Message}");
        }

        try
        {
            if (_devServerProcess is { HasExited: false })
            {
                _devServerProcess.Kill(entireProcessTree: true);
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"TrainingScreenFixture: arrêt du serveur de dev en échec — {ex.Message}");
        }
    }

    /// <summary>
    /// Connecte un nouvel onglet (contexte isolé, cookies/localStorage propres) en passant par le
    /// vrai flux self-service de `LoginForm` (issue #53) : saisit l'email, soumet, attend la
    /// session établie. Fonctionne sans mailbox réelle car `login` ne vérifie pas
    /// la boîte mail (compromis de sécurité v1 assumé). `.calendrier-list`/`.error` en plus de
    /// `.card-list`/`.empty` (issue #191) : un Utilisateur sans aucune Équipe atterrit sur
    /// Calendrier, pas Entraînement/Match.
    /// </summary>
    public async Task<IPage> LoginAsync(string email)
    {
        var page = await Browser.NewPageAsync();
        await page.GotoAsync(BaseUrl);
        await page.FillAsync(".login input[autocomplete=username]", email);
        await page.ClickAsync("button[type=submit]");
        await page.WaitForSelectorAsync(".card-list, .calendrier-list, .empty, .error", new PageWaitForSelectorOptions { Timeout = 15_000 });
        return page;
    }

    /// <summary>
    /// Nettoyage direct REST d'une `training_cancellation` créée par un test — pas de bouton de
    /// suppression dans l'UI (hors scope #21), donc pas d'autre moyen de revenir à l'état initial.
    /// Utilise le token de session de la page déjà connectée (Entraîneur/Admin), soumis à sa RLS.
    /// </summary>
    public async Task<Guid> FindTrainingCancellationIdAsync(IPage page, DateTime startDate, DateTime endDate)
    {
        var accessToken = await GetAccessTokenAsync(page);
        var startParam = startDate.ToString("yyyy-MM-dd");
        var endParam = endDate.ToString("yyyy-MM-dd");
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"{_supabase.Url}/rest/v1/training_cancellation?start_date=eq.{startParam}&end_date=eq.{endParam}&select=id");
        request.Headers.Add("Authorization", $"Bearer {accessToken}");
        request.Headers.Add("apikey", _supabase.AnonKey);

        using var response = await Http.SendAsync(request);
        response.EnsureSuccessStatusCode();
        var rows = await response.Content.ReadFromJsonAsync<JsonElement>();
        return rows.EnumerateArray().Single().GetProperty("id").GetGuid();
    }

    public async Task DeleteTrainingCancellationAsync(IPage page, Guid id)
    {
        var accessToken = await GetAccessTokenAsync(page);
        using var request = new HttpRequestMessage(HttpMethod.Delete, $"{_supabase.Url}/rest/v1/training_cancellation?id=eq.{id}");
        request.Headers.Add("Authorization", $"Bearer {accessToken}");
        request.Headers.Add("apikey", _supabase.AnonKey);

        using var response = await Http.SendAsync(request);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>
    /// Résout l'id d'un Utilisateur fixture par son email via la RPC `get_user_by_email` (déjà
    /// utilisée par l'Edge Function send-test-reminder, issue #101) — l'écran Membres n'expose pas
    /// <c>data-user-id</c> par ligne, contrairement à l'ancien écran Équipe (retiré, issue #182).
    /// Nécessaire pour le nettoyage `DeleteUserAsync` en fin de test.
    /// Appelée en service_role : la RPC est fermée à anon/authenticated (énumération des comptes).
    /// </summary>
    public async Task<Guid> ResolveUserIdByEmailAsync(string email)
    {
        var serviceRoleKey = LoadLocalServiceRoleKey();
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{_supabase.Url}/rest/v1/rpc/get_user_by_email")
        {
            Content = JsonContent.Create(new { p_email = email }),
        };
        request.Headers.Add("Authorization", $"Bearer {serviceRoleKey}");
        request.Headers.Add("apikey", serviceRoleKey);

        using var response = await Http.SendAsync(request);
        response.EnsureSuccessStatusCode();
        var rows = await response.Content.ReadFromJsonAsync<JsonElement>();
        return rows.EnumerateArray().Single().GetProperty("id").GetGuid();
    }

    /// <summary>
    /// Nettoyage direct de l'Edge Function `delete-user` (jamais appelée depuis l'UI) : supprime
    /// définitivement un Utilisateur fixture créé par un test Playwright (ex. MembersListScreenTests), pour
    /// que les tests ne laissent plus de "Recrue …" trainer en base après chaque run.
    /// </summary>
    public async Task DeleteUserAsync(IPage page, Guid userId)
    {
        var accessToken = await GetAccessTokenAsync(page);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{_supabase.Url}/functions/v1/delete-user")
        {
            Content = JsonContent.Create(new { userId }),
        };
        request.Headers.Add("Authorization", $"Bearer {accessToken}");
        request.Headers.Add("apikey", _supabase.AnonKey);

        using var response = await Http.SendAsync(request);
        response.EnsureSuccessStatusCode();
    }

    // Session persistée par BrowserSessionPersistence (voir HandballAsb.Web.Auth) — même forme JSON
    // (snake_case) que l'API Gotrue.
    private static async Task<string> GetAccessTokenAsync(IPage page)
    {
        var sessionJson = await page.EvaluateAsync<string>("() => localStorage.getItem('handball-asb.supabase.session')");
        using var doc = JsonDocument.Parse(sessionJson);
        return doc.RootElement.GetProperty("access_token").GetString()
            ?? throw new InvalidOperationException("Session sans access_token.");
    }

    private void StartDevServer()
    {
        var webProjectDir = Path.Combine(RepoRoot(), "src", "HandballAsb.Web");
        var startInfo = new ProcessStartInfo
        {
            FileName = "dotnet",
            Arguments = $"run --no-launch-profile --urls {BaseUrl}",
            WorkingDirectory = webProjectDir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        startInfo.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";

        _devServerProcess = new Process { StartInfo = startInfo };
        _devServerProcess.Start();
    }

    private static async Task WaitUntilReadyAsync(string baseUrl, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                using var response = await Http.GetAsync(baseUrl);
                if (response.IsSuccessStatusCode)
                {
                    return;
                }
            }
            catch (HttpRequestException)
            {
            }

            await Task.Delay(500);
        }

        throw new TimeoutException($"Le serveur de dev ({baseUrl}) n'a pas démarré dans le délai imparti.");
    }

    // appsettings.Development.json et non appsettings.json : le serveur de dev tourne en
    // Development, donc l'app parle au Supabase local — les appels REST de nettoyage doivent
    // viser le même backend (et jamais la prod).
    private static (string Url, string AnonKey) LoadSupabaseConfig()
    {
        var path = Path.Combine(RepoRoot(), "src", "HandballAsb.Web", "wwwroot", "appsettings.Development.json");
        using var stream = File.OpenRead(path);
        var json = JsonDocument.Parse(stream);
        var supabase = json.RootElement.GetProperty("Supabase");
        return (supabase.GetProperty("Url").GetString()!, supabase.GetProperty("AnonKey").GetString()!);
    }

    // Clé service_role du Supabase local, lue à la volée via `supabase status` et gardée en mémoire :
    // jamais écrite dans un fichier, surtout pas dans wwwroot (servi au navigateur).
    // Refuse toute URL non locale, pour ne jamais utiliser une clé admin contre la prod.
    private string LoadLocalServiceRoleKey()
    {
        var host = new Uri(_supabase.Url).Host;
        if (host is not ("127.0.0.1" or "localhost"))
        {
            throw new InvalidOperationException($"Clé service_role refusée : Supabase non local ({host}).");
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = "supabase",
            Arguments = "status -o env",
            WorkingDirectory = RepoRoot(),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        using var process = Process.Start(startInfo)!;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();

        // Format `SERVICE_ROLE_KEY="..."`.
        var line = output.Split('\n').FirstOrDefault(l => l.StartsWith("SERVICE_ROLE_KEY="))
            ?? throw new InvalidOperationException("SERVICE_ROLE_KEY absent de `supabase status` : la stack locale est-elle démarrée ?");
        return line["SERVICE_ROLE_KEY=".Length..].Trim().Trim('"');
    }

    // Racine du repo déduite du chemin de ce fichier source,
    // pour rester indépendant du répertoire courant d'où `dotnet test` est lancé.
    private static string RepoRoot([CallerFilePath] string here = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", ".."));
}

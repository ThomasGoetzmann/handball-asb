using System.Diagnostics;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Playwright;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// Démarre le serveur de dev Blazor et un navigateur Chromium une seule fois pour toute la classe de tests
/// (partagés via <c>IClassFixture</c>),
/// contre le vrai projet Supabase configuré dans wwwroot/appsettings.json — pas de mock.
/// Ces tests exercent donc la vraie désérialisation Postgrest
/// (voir <see cref="HandballAsb.Web.Models.PostgrestDateTimeExtensions"/>), jamais couverte par les tests unitaires purs.
/// </summary>
public sealed class TrainingScreenFixture : IAsyncLifetime
{
    private const string BaseUrl = "http://127.0.0.1:5179";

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
    /// Connecte un nouvel onglet (contexte isolé, cookies/localStorage propres)
    /// via le lien généré par l'Edge Function `generate-login-link` —
    /// elle renvoie le lien sans vérifier la boîte mail (compromis de sécurité v1 assumé),
    /// ce qui sert ici de point d'entrée de test sans mailbox réelle.
    /// </summary>
    public async Task<IPage> LoginAsync(string email)
    {
        var link = await GenerateLoginLinkAsync(email);
        var page = await Browser.NewPageAsync();
        await page.GotoAsync(link);
        await page.WaitForSelectorAsync(".card-list, .empty", new PageWaitForSelectorOptions { Timeout = 15_000 });
        return page;
    }

    private async Task<string> GenerateLoginLinkAsync(string email)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{_supabase.Url}/functions/v1/generate-login-link")
        {
            Content = JsonContent.Create(new { email, redirectTo = BaseUrl + "/" }),
        };
        request.Headers.Add("Authorization", $"Bearer {_supabase.AnonKey}");
        request.Headers.Add("apikey", _supabase.AnonKey);

        using var response = await Http.SendAsync(request);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("action_link").GetString()
            ?? throw new InvalidOperationException("Réponse de generate-login-link sans action_link.");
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

    private static (string Url, string AnonKey) LoadSupabaseConfig()
    {
        var path = Path.Combine(RepoRoot(), "src", "HandballAsb.Web", "wwwroot", "appsettings.json");
        using var stream = File.OpenRead(path);
        var json = JsonDocument.Parse(stream);
        var supabase = json.RootElement.GetProperty("Supabase");
        return (supabase.GetProperty("Url").GetString()!, supabase.GetProperty("AnonKey").GetString()!);
    }

    // Racine du repo déduite du chemin de ce fichier source,
    // pour rester indépendant du répertoire courant d'où `dotnet test` est lancé.
    private static string RepoRoot([CallerFilePath] string here = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", ".."));
}

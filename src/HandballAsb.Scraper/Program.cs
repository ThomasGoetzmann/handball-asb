using HandballAsb.Scraper;
using HandballAsb.Scraper.Ffhb;
using HandballAsb.Scraper.Repositories;
using Supabase;

var supabaseUrl = RequireEnv("SUPABASE_URL");
var serviceRoleKey = RequireEnv("SUPABASE_SERVICE_ROLE_KEY");

var supabase = new Client(supabaseUrl, serviceRoleKey, new SupabaseOptions { AutoConnectRealtime = false });
await supabase.InitializeAsync();

using var http = new HttpClient();
// User-Agent identifiant et joignable (spec §6.4/research §5.3) — jamais d'UA navigateur usurpé.
http.DefaultRequestHeaders.UserAgent.ParseAdd(
    "HandballAsbScraper/1.0 (+https://github.com/ThomasGoetzmann/handball-asb; club de Betschdorf)");

var runner = new ScraperRunner(
    new SupabaseCompetitionRepository(supabase),
    new FfhbHtmlClient(http),
    new FfhbIcsClient(http),
    new SupabaseMatchRepository(supabase),
    new SupabaseScraperRunRepository(supabase),
    ScraperOptions.Betschdorf);

await runner.RunAsync();

static string RequireEnv(string name) =>
    Environment.GetEnvironmentVariable(name)
        ?? throw new InvalidOperationException($"Variable d'environnement {name} manquante.");

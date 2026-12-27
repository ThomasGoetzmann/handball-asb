#:package Microsoft.Playwright@1.*
#:property PublishAot=false
// Captures d'écran de l'app locale (./scripts/rundev.sh lancé au préalable), pour contrôler un changement visuel.
// Chaque écran est pris en mobile (390 px) et ordinateur (1200 px), en clair et en sombre.
// Usage : dotnet run scripts/Screenshots.cs -- [--user <email>] [--url <url>] [--style Rectangulaire|Arrondi|Noel|NouvelAn] [--out <dossier>] [route...]
// Défauts : joueur01, style de l'appareil, .tmp/screenshots, routes login et entrainements.
// Tout appel réseau hors de la machine est bloqué : lancé par erreur sur runprod.sh, le script ne touche pas la prod.
// PublishAot=false : Playwright sérialise par réflexion, coupée par défaut dans un script .cs.
// Sortie : 0 captures faites, 1 app ou connexion en échec, 2 arguments invalides.
using Microsoft.Playwright;

const float timeout = 60_000;

var baseUrl = "http://localhost:5145";
var user = "joueur01.local@yopmail.com";
string? style = null;
var output = Path.Combine(".tmp", "screenshots");
var routes = new List<string>();

for (var i = 0; i < args.Length; i++)
{
    if (!args[i].StartsWith("--", StringComparison.Ordinal))
    {
        routes.Add(args[i].Trim('/'));
        continue;
    }

    if (i + 1 >= args.Length || args[i] is not ("--user" or "--url" or "--style" or "--out"))
    {
        Console.Error.WriteLine($"screenshots : option inconnue ou sans valeur : {args[i]}");
        return 2;
    }

    var value = args[++i];
    switch (args[i - 1])
    {
        case "--user": user = value; break;
        case "--url": baseUrl = value.TrimEnd('/'); break;
        case "--style": style = value; break;
        case "--out": output = value; break;
    }
}

if (style is not (null or "Rectangulaire" or "Arrondi" or "Noel" or "NouvelAn"))
{
    Console.Error.WriteLine($"screenshots : style inconnu : {style}");
    return 2;
}

if (routes.Count == 0)
{
    routes.AddRange(["login", "entrainements"]);
}

// Sans effet si Chromium est déjà installé.
if (Microsoft.Playwright.Program.Main(["install", "chromium"]) != 0)
{
    return 1;
}

Directory.CreateDirectory(output);
var blocked = new System.Collections.Concurrent.ConcurrentDictionary<string, bool>();
using var playwright = await Playwright.CreateAsync();
await using var browser = await playwright.Chromium.LaunchAsync();

try
{
    // Une seule connexion, dont la session est reprise par toutes les captures.
    var loginContext = await browser.NewContextAsync();
    await BlockRemoteCallsAsync(loginContext);
    var loginPage = await loginContext.NewPageAsync();
    await loginPage.GotoAsync(baseUrl);
    await loginPage.FillAsync(".login input[autocomplete=username]", user, new() { Timeout = timeout });
    await loginPage.ClickAsync(".login button[type=submit]");
    await loginPage.WaitForSelectorAsync(".tab-bar", new() { Timeout = timeout });
    var session = await loginContext.StorageStateAsync();

    foreach (var scheme in new[] { ColorScheme.Light, ColorScheme.Dark })
    {
        foreach (var width in new[] { 390, 1200 })
        {
            foreach (var route in routes)
            {
                await using var context = await browser.NewContextAsync(new()
                {
                    ViewportSize = new() { Width = width, Height = 844 },
                    ColorScheme = scheme,
                    StorageState = route == "login" ? null : session,
                });
                await BlockRemoteCallsAsync(context);
                if (style is not null)
                {
                    // Le drapeau noel-2026-applique empêche index.html de forcer Noël par-dessus.
                    await context.AddInitScriptAsync(
                        "localStorage.setItem('handball-asb.preferences.noel-2026-applique', '1');" +
                        $"localStorage.setItem('handball-asb.preferences.style', '{style}');");
                }

                var page = await context.NewPageAsync();
                await page.GotoAsync($"{baseUrl}/{route}");
                await page.WaitForSelectorAsync(route == "login" ? ".login" : ".tab-bar", new() { Timeout = timeout });
                await page.WaitForFunctionAsync("() => !document.querySelector('.loading')", null, new() { Timeout = timeout });
                // Laisse finir les animations d'entrée.
                await page.WaitForTimeoutAsync(1_000);

                var name = string.Concat(route.Select(c => char.IsLetterOrDigit(c) ? c : '-'));
                var file = Path.Combine(output, $"{name}-{width}-{(scheme == ColorScheme.Dark ? "sombre" : "clair")}.png");
                await page.ScreenshotAsync(new() { Path = file });
                Console.WriteLine(file);
            }
        }
    }
}
catch (Exception ex) when (ex is PlaywrightException or TimeoutException)
{
    Console.Error.WriteLine(blocked.IsEmpty
        ? $"screenshots : échec, l'app tourne-t-elle (./scripts/rundev.sh) ? {ex.Message}"
        : $"screenshots : l'app vise un serveur distant ({string.Join(", ", blocked.Keys)}), la lancer avec ./scripts/rundev.sh.");
    return 1;
}

return 0;

Task BlockRemoteCallsAsync(IBrowserContext context) => context.RouteAsync("**/*", route =>
{
    var uri = new Uri(route.Request.Url);
    if (uri.IsLoopback || uri.Scheme is "data" or "blob")
    {
        return route.ContinueAsync();
    }

    blocked.TryAdd(uri.Host, true);
    return route.AbortAsync();
});

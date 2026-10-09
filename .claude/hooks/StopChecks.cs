// Hook Stop : vérifie chaque zone du code modifiée depuis sa dernière vérification réussie.
// En cas d'échec, exit 2 renvoie les erreurs à Claude pour qu'il les corrige.
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

Directory.SetCurrentDirectory(Environment.GetEnvironmentVariable("CLAUDE_PROJECT_DIR")!);

// Évite une boucle infinie si Claude est déjà en train de corriger suite à un échec précédent.
var input = JsonNode.Parse(Console.In.ReadToEnd());
if (input?["stop_hook_active"]?.GetValue<bool>() == true)
{
    return 0;
}

var failures = new List<string>();

Check("dotnet", ["*.cs", "*.razor", "*.csproj", "*.props", "*.targets", "*.slnx", ".editorconfig"], () =>
{
    var build = Run("dotnet", ["build", "HandballAsb.slnx", "--nologo", "-v", "q", "-clp:NoSummary"]);
    if (build.ExitCode != 0)
    {
        var errors = build.Output.Split('\n').Where(l => l.Contains("error")).Distinct().Order().Take(30);
        return "dotnet build HandballAsb.slnx a échoué :\n" + string.Join('\n', errors);
    }

    // Pas les tests Playwright, qui nécessitent un navigateur.
    string[] projects = ["tests/HandballAsb.Web.Tests/HandballAsb.Web.Tests.csproj", "tests/HandballAsb.Scraper.Tests/HandballAsb.Scraper.Tests.csproj"];
    foreach (var project in projects)
    {
        var test = Run("dotnet", ["test", project, "--no-build", "-p:TestingPlatformShowTestsFailure=true"]);
        if (test.ExitCode != 0)
        {
            // Garde le nom, le message et la ligne de chaque test en échec, sans les frames du framework.
            var failed = test.Output.Split('\n').Where(l => l.Contains("error test failed") && !l.Contains(" at System.")).Take(30);
            return $"dotnet test {project} a échoué :\n" + string.Join('\n', failed);
        }
    }
    return null;
});

Check("deno", ["supabase/functions"], () =>
{
    var test = Run("deno", ["test", "--reporter=dot", "--quiet"], "supabase/functions");
    if (test.ExitCode == 0)
    {
        return null;
    }

    // Le reporter dot affiche un caractère par test : seules les erreurs détaillées sont utiles.
    var errors = test.Output.Split('\n').Where(l => l.Trim() is not ("." or "!" or ""));
    return "deno test (supabase/functions) a échoué :\n" + Tail(string.Join('\n', errors));
});

// La stack locale n'est jamais démarrée ici : trop lent, c'est au développeur de la lancer.
// Sans elle, la vérification reste en attente et sera faite au prochain Stop.
Check("pgtap", ["supabase/migrations", "supabase/tests"], () =>
{
    var migrate = Run("supabase", ["migration", "up", "--local"]);
    if (migrate.ExitCode != 0)
    {
        return "supabase migration up --local a échoué :\n" + Tail(migrate.Output);
    }

    var test = Run("supabase", ["test", "db", "--local"]);
    return test.ExitCode == 0 ? null : "supabase test db --local a échoué :\n" + Tail(test.Output);
}, precondition: () => Run("supabase", ["status"]).ExitCode == 0);

if (failures.Count == 0)
{
    return 0;
}

Console.Error.WriteLine(string.Join("\n\n", failures));
return 2;

// Lance la vérification si les fichiers de la zone ont changé,
// et mémorise leur empreinte en cas de succès.
void Check(string name, string[] paths, Func<string?> verify, Func<bool>? precondition = null)
{
    var stamp = $".tmp/last-check-{name}.sha";
    var current = Fingerprint(paths);
    if (File.Exists(stamp) && File.ReadAllText(stamp).Trim() == current)
    {
        return;
    }
    if (precondition?.Invoke() == false)
    {
        return;
    }

    var error = verify();
    if (error is not null)
    {
        failures.Add(error);
        return;
    }
    Directory.CreateDirectory(".tmp");
    File.WriteAllText(stamp, current);
}

string Fingerprint(string[] paths)
{
    using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    var files = Run("git", ["ls-files", "-c", "-o", "--exclude-standard", "--", .. paths])
        .Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Distinct().Order();
    foreach (var f in files.Where(File.Exists))
    {
        hash.AppendData(Encoding.UTF8.GetBytes(f));
        hash.AppendData(File.ReadAllBytes(f));
    }
    return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
}

static string Tail(string output, int lines = 40) =>
    string.Join('\n', output.Split('\n', StringSplitOptions.RemoveEmptyEntries).TakeLast(lines));

(int ExitCode, string Output) Run(string file, string[] args, string? workingDirectory = null)
{
    var psi = new ProcessStartInfo(file, args)
    {
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        WorkingDirectory = workingDirectory ?? "",
    };
    psi.Environment["NO_COLOR"] = "1";
    using var p = Process.Start(psi)!;
    // Lecture parallèle des deux flux, sinon un buffer plein peut bloquer le processus.
    var stderr = p.StandardError.ReadToEndAsync();
    var output = p.StandardOutput.ReadToEnd() + stderr.Result;
    p.WaitForExit();
    return (p.ExitCode, output);
}

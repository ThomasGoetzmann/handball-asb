// Hook Stop : vérifie chaque zone du code modifiée depuis sa dernière vérification réussie.
// En cas d'échec, exit 2 renvoie les erreurs à Claude pour qu'il les corrige.
// Les avertissements ne bloquent pas : ils sont affichés à l'utilisateur.
// Seuils, modes (bloque ou avertit) et échéances : voir CONSTRAINTS.md.
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Text.Json.Nodes;

Directory.SetCurrentDirectory(Environment.GetEnvironmentVariable("CLAUDE_PROJECT_DIR")!);

// Évite une boucle infinie si Claude est déjà en train de corriger suite à un échec précédent.
var input = JsonNode.Parse(Console.In.ReadToEnd());
if (input?["stop_hook_active"]?.GetValue<bool>() == true)
{
    return 0;
}

var failures = new List<string>();
var warnings = new List<string>();

// Les tests d'architecture avertissent jusqu'à l'échéance de CONSTRAINTS.md, seule source, puis bloquent.
// Sans échéance lisible, ils bloquent.
var deadline = Regex.Match(File.ReadAllText("CONSTRAINTS.md"), @"avertit jusqu'au \*\*(\d{4}-\d{2}-\d{2})\*\*");
var architectureBlocksFrom = deadline.Success ? DateOnly.Parse(deadline.Groups[1].Value) : DateOnly.MinValue;
var architectureBlocks = DateOnly.FromDateTime(DateTime.Today) >= architectureBlocksFrom;

// Le socle et les secrets dépendent de l'état git, pas d'une zone de fichiers : ils tournent à chaque Stop.
var floor = Run("dotnet", ["run", "scripts/FloorGuard.cs"]);
if (floor.ExitCode != 0)
{
    failures.Add(floor.ExitCode == 2 ? "Garde du socle impossible à exécuter :\n" + Tail(floor.Output) : Tail(floor.Output));
}
failures.AddRange(SecretFindings());

Check("dotnet", ["*.cs", "*.razor", "*.csproj", "*.props", "*.targets", "*.slnx", ".editorconfig"], () =>
{
    var build = Run("dotnet", ["build", "HandballAsb.slnx", "--nologo", "-v", "q", "-clp:NoSummary"]);
    if (build.ExitCode != 0)
    {
        var errors = build.Output.Split('\n').Where(l => l.Contains("error")).Distinct().Order().Take(30);
        return "dotnet build HandballAsb.slnx a échoué :\n" + string.Join('\n', errors);
    }

    // Pas les tests Playwright, qui nécessitent un navigateur.
    const string webTests = "tests/HandballAsb.Web.Tests/HandballAsb.Web.Tests.csproj";
    string[] projects = [webTests, "tests/HandballAsb.Scraper.Tests/HandballAsb.Scraper.Tests.csproj"];
    var reports = new List<string>();
    Directory.CreateDirectory(".tmp/cov");
    foreach (var project in projects)
    {
        var report = Path.GetFullPath($".tmp/cov/{Path.GetFileNameWithoutExtension(project)}.cobertura.xml");
        File.Delete(report);
        string[] platformArgs = ["--coverage", "--coverage-output-format", "cobertura", "--coverage-output", report];
        // Avant l'échéance, les tests d'architecture sont lancés à part, en avertissement.
        if (project == webTests && !architectureBlocks)
        {
            platformArgs = [.. platformArgs, "--filter-not-trait", "Category=Architecture"];
        }
        var test = Run("dotnet", ["test", project, "--no-build", "-p:TestingPlatformShowTestsFailure=true", "--", .. platformArgs]);
        if (test.ExitCode != 0)
        {
            return $"dotnet test {project} a échoué :\n" + FailedTests(test.Output);
        }
        reports.Add(report);
    }

    if (!architectureBlocks)
    {
        var architecture = Run("dotnet", ["test", webTests, "--no-build", "-p:TestingPlatformShowTestsFailure=true", "--", "--filter-trait", "Category=Architecture"]);
        if (architecture.ExitCode != 0)
        {
            warnings.Add($"Architecture (bloquante à partir du {architectureBlocksFrom:yyyy-MM-dd}) :\n" + FailedTests(architecture.Output));
        }
    }

    // La couverture n'est jamais bloquante. --ratchet relève les planchers de CONSTRAINTS.md quand la mesure monte.
    var coverage = Run("dotnet", ["run", "scripts/CoverageCheck.cs", "--", "--ratchet", .. reports]);
    if (coverage.ExitCode != 0)
    {
        warnings.Add("Couverture (avertit seulement) :\n" + Tail(coverage.Output));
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
    // CLI v3 : la stack locale est la cible par défaut (`--local` est déprécié et ne fait plus rien).
    var migrate = Run("supabase", ["migration", "up"]);
    if (migrate.ExitCode != 0)
    {
        return "supabase migration up a échoué :\n" + Tail(migrate.Output);
    }

    var test = Run("supabase", ["test", "db"]);
    return test.ExitCode == 0 ? null : "supabase test db a échoué :\n" + Tail(test.Output);
}, precondition: () => Run("supabase", ["status"]).ExitCode == 0);

if (failures.Count == 0)
{
    if (warnings.Count > 0)
    {
        Console.WriteLine(new JsonObject { ["systemMessage"] = "Avertissements (CONSTRAINTS.md) :\n\n" + string.Join("\n\n", warnings) }.ToJsonString());
    }
    return 0;
}

Console.Error.WriteLine(string.Join("\n\n", failures));
return 2;

// Lance la vérification si les fichiers de la zone ont changé,
// et mémorise leur empreinte en cas de succès.
// Les avertissements sont mémorisés aussi, pour rester affichés tant que la zone ne change pas.
void Check(string name, string[] paths, Func<string?> verify, Func<bool>? precondition = null)
{
    var stamp = $".tmp/last-check-{name}.sha";
    var warningsFile = $".tmp/last-warnings-{name}.txt";
    var current = Fingerprint(paths);
    if (File.Exists(stamp) && File.ReadAllText(stamp).Trim() == current)
    {
        if (File.Exists(warningsFile))
        {
            warnings.Add(File.ReadAllText(warningsFile));
        }
        return;
    }
    if (precondition?.Invoke() == false)
    {
        return;
    }

    var warningsBefore = warnings.Count;
    var error = verify();
    if (error is not null)
    {
        failures.Add(error);
        return;
    }
    Directory.CreateDirectory(".tmp");
    File.WriteAllText(stamp, current);
    if (warnings.Count > warningsBefore)
    {
        File.WriteAllText(warningsFile, string.Join("\n\n", warnings.Skip(warningsBefore)));
    }
    else
    {
        File.Delete(warningsFile);
    }
}

// Secrets : l'historique git, puis les fichiers modifiés ou non suivis que l'historique ne contient pas encore.
List<string> SecretFindings()
{
    var findings = new List<string>();
    if (!Available("gitleaks"))
    {
        findings.Add("gitleaks est introuvable : l'installer (voir CONSTRAINTS.md).");
        return findings;
    }

    var history = Run("gitleaks", ["detect", "--redact", "--no-banner"]);
    if (history.ExitCode != 0)
    {
        findings.Add("gitleaks a trouvé des secrets dans l'historique git :\n" + Tail(history.Output));
    }

    // Copie dans un dossier ignoré par git, qui garde les chemins relatifs pour que .gitleaks.toml s'applique.
    const string scanDirectory = ".tmp/gitleaks-scan";
    if (Directory.Exists(scanDirectory))
    {
        Directory.Delete(scanDirectory, true);
    }
    var changed = Run("git", ["ls-files", "-m", "-o", "--exclude-standard"])
        .Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Distinct()
        .Where(f => File.Exists(f) && new FileInfo(f).Length < 2_000_000);
    foreach (var path in changed)
    {
        var target = Path.Combine(scanDirectory, path);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(path, target);
    }
    if (Directory.Exists(scanDirectory))
    {
        var scan = Run("gitleaks", ["dir", scanDirectory, "--redact", "--no-banner", "--config", ".gitleaks.toml"]);
        if (scan.ExitCode != 0)
        {
            findings.Add("gitleaks a trouvé des secrets dans les fichiers modifiés :\n" + Tail(scan.Output));
        }
    }
    return findings;
}

bool Available(string tool)
{
    try
    {
        return Run(tool, ["version"]).ExitCode == 0;
    }
    catch (System.ComponentModel.Win32Exception)
    {
        return false;
    }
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

// Garde le nom, le message et la ligne de chaque test en échec, sans les frames du framework.
static string FailedTests(string output) =>
    string.Join('\n', output.Split('\n')
        .Where(l => l.Contains("error test failed") && !l.Contains(" at System.") && !l.Contains("Stack Trace:") && !l.Contains("--- End of stack trace"))
        .Take(30));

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

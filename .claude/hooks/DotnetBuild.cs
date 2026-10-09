// Hook Stop : build la solution si le code a changé depuis le dernier build réussi.
// En cas d'échec, exit 2 renvoie les erreurs à Claude pour qu'il les corrige.
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

Directory.SetCurrentDirectory(Environment.GetEnvironmentVariable("CLAUDE_PROJECT_DIR")!);

// Évite une boucle infinie si Claude est déjà en train de corriger suite à un échec précédent.
var input = JsonNode.Parse(Console.In.ReadToEnd());
if (input?["stop_hook_active"]?.GetValue<bool>() == true) return 0;

string[] patterns = ["*.cs", "*.razor", "*.csproj", "*.props", "*.targets", "*.slnx"];
var stamp = ".tmp/last-build.sha";

var current = Fingerprint();
if (File.Exists(stamp) && File.ReadAllText(stamp).Trim() == current) return 0;

var build = Run("dotnet", "build", "HandballAsb.slnx", "--nologo", "-v", "q", "-clp:NoSummary");
if (build.ExitCode == 0)
{
    Directory.CreateDirectory(".tmp");
    File.WriteAllText(stamp, current);
    return 0;
}

var errors = build.Output.Split('\n').Where(l => l.Contains("error")).Distinct().Order().Take(30);
Console.Error.WriteLine("dotnet build HandballAsb.slnx a échoué :");
Console.Error.WriteLine(string.Join('\n', errors));
return 2;

string Fingerprint()
{
    using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    hash.AppendData(Encoding.UTF8.GetBytes(Run("git", "rev-parse", "HEAD").Output));
    var files = Run("git", ["ls-files", "-m", "-o", "--exclude-standard", "--", .. patterns])
        .Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Order();
    foreach (var f in files.Where(File.Exists))
    {
        hash.AppendData(Encoding.UTF8.GetBytes(f));
        hash.AppendData(File.ReadAllBytes(f));
    }
    return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
}

(int ExitCode, string Output) Run(string file, params string[] args)
{
    var psi = new ProcessStartInfo(file, args) { RedirectStandardOutput = true, RedirectStandardError = true };
    using var p = Process.Start(psi)!;
    var output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
    p.WaitForExit();
    return (p.ExitCode, output);
}

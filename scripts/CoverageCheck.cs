// Couverture de CONSTRAINTS.md : plancher par projet, puis lignes modifiées depuis la base.
// Ne bloque jamais : c'est l'appelant qui décide quoi faire d'un code de sortie 1.
// Avec --ratchet, un plancher que la mesure dépasse de plus de la tolérance est relevé dans CONSTRAINTS.md (jamais baissé).
// Usage : dotnet run scripts/CoverageCheck.cs -- [--base <ref>] [--ratchet] <rapport.cobertura.xml>...
// Sortie : 0 conforme, 1 sous un seuil, 2 impossible à exécuter.
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;

const double ratchetTolerance = 0.5;
var baseRef = "origin/main";
var ratchet = false;
var reports = new List<string>();
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--base" && i + 1 < args.Length)
    {
        baseRef = args[++i];
    }
    else if (args[i] == "--ratchet")
    {
        ratchet = true;
    }
    else
    {
        reports.Add(Path.GetFullPath(args[i]));
    }
}
if (reports.Count == 0)
{
    return Bail("aucun rapport cobertura donné.");
}

var top = Git("rev-parse", "--show-toplevel")?.Trim();
if (string.IsNullOrEmpty(top))
{
    return Bail("pas dans un dépôt git.");
}
Directory.SetCurrentDirectory(top);

var mergeBase = Git("merge-base", baseRef, "HEAD")?.Trim();
if (string.IsNullOrEmpty(mergeBase))
{
    return Bail($"pas de merge-base avec {baseRef} (clone superficiel ? utiliser fetch-depth: 0).");
}

// Les seuils viennent de CONSTRAINTS.md, qui reste la seule source.
var constraints = File.ReadAllText("CONSTRAINTS.md");
var floors = Regex.Matches(constraints, @"^\|\s*Couverture\s+`([\w.]+)`\s*\|[^\n]*?≥\s*(\d+(?:\.\d+)?)\s*%", RegexOptions.Multiline)
    .ToDictionary(m => m.Groups[1].Value, m => double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture));
var changedThresholdMatch = Regex.Match(constraints, @"^\|\s*Couverture : lignes modifiées\s*\|\s*≥\s*(\d+)\s*%", RegexOptions.Multiline);
if (floors.Count == 0 || !changedThresholdMatch.Success)
{
    return Bail("seuils de couverture introuvables dans CONSTRAINTS.md.");
}
var changedThreshold = double.Parse(changedThresholdMatch.Groups[1].Value, CultureInfo.InvariantCulture);

// Lignes mesurées par fichier : numéro de ligne -> nombre de passages.
var coverage = new Dictionary<string, Dictionary<int, int>>();
var summary = new List<string>();
var rates = new Dictionary<string, double>();
var shortfalls = new List<string>();
foreach (var report in reports)
{
    var doc = XDocument.Load(report);
    foreach (var package in doc.Descendants("package"))
    {
        var name = (string?)package.Attribute("name") ?? "";
        var rate = double.Parse((string)package.Attribute("line-rate")!, CultureInfo.InvariantCulture) * 100;
        if (!floors.TryGetValue(name, out var floor))
        {
            continue;
        }
        rates[name] = rate;
        summary.Add($"{name} : {rate:0.0} % (plancher {floor:0.0} %)");
        if (rate < floor)
        {
            shortfalls.Add($"{name} : couverture {rate:0.0} % sous le plancher de {floor:0.0} %.");
        }
    }
    foreach (var cls in doc.Descendants("class"))
    {
        var relative = Path.GetRelativePath(top, (string)cls.Attribute("filename")!).Replace('\\', '/');
        if (!coverage.TryGetValue(relative, out var lines))
        {
            coverage[relative] = lines = [];
        }
        foreach (var line in cls.Descendants("line"))
        {
            var number = int.Parse((string)line.Attribute("number")!, CultureInfo.InvariantCulture);
            var hits = int.Parse((string)line.Attribute("hits")!, CultureInfo.InvariantCulture);
            lines[number] = Math.Max(lines.GetValueOrDefault(number), hits);
        }
    }
}

// Le plancher ne fait que monter : mesure moins la tolérance, arrondie vers le bas, seulement si c'est plus haut.
if (ratchet)
{
    var updated = constraints;
    foreach (var (name, rate) in rates)
    {
        var raised = Math.Floor((rate - ratchetTolerance) * 10) / 10;
        if (raised <= floors[name])
        {
            continue;
        }
        var row = new Regex(@"^(\|\s*Couverture\s+`" + Regex.Escape(name) + @"`\s*\|)[^|\n]*\|[^|\n]*\|", RegexOptions.Multiline);
        updated = row.Replace(updated, $"$1 {rate.ToString("0.0", CultureInfo.InvariantCulture)} % | ≥ {raised.ToString("0.0", CultureInfo.InvariantCulture)} % |");
        summary.Add($"{name} : plancher relevé de {floors[name]:0.0} % à {raised:0.0} %");
    }
    if (updated != constraints)
    {
        updated = Regex.Replace(updated, @"Mesuré le \d{4}-\d{2}-\d{2}", $"Mesuré le {DateTime.Now:yyyy-MM-dd}");
        File.WriteAllText("CONSTRAINTS.md", updated);
    }
}

// Lignes ajoutées ou modifiées sous src/ : le diff, plus les fichiers non suivis entiers.
var changed = new Dictionary<string, HashSet<int>>();
var diff = Git("diff", "--unified=0", "--no-color", "--no-ext-diff", mergeBase, "--", "src");
var untracked = Git("ls-files", "--others", "--exclude-standard", "--", "src");
if (diff is null || untracked is null)
{
    return Bail("impossible de lire le diff.");
}
var current = "";
foreach (var line in diff.Split('\n'))
{
    if (line.StartsWith("+++ "))
    {
        current = line[4..] is var path && path.StartsWith("b/") ? path[2..] : "";
    }
    else if (current.Length > 0 && Regex.Match(line, @"^@@ -\d+(?:,\d+)? \+(\d+)(?:,(\d+))? @@") is { Success: true } hunk)
    {
        var start = int.Parse(hunk.Groups[1].Value, CultureInfo.InvariantCulture);
        var count = hunk.Groups[2].Success ? int.Parse(hunk.Groups[2].Value, CultureInfo.InvariantCulture) : 1;
        if (!changed.TryGetValue(current, out var set))
        {
            changed[current] = set = [];
        }
        set.UnionWith(Enumerable.Range(start, count));
    }
}
foreach (var path in untracked.Split('\n', StringSplitOptions.RemoveEmptyEntries))
{
    if (File.Exists(path))
    {
        changed[path] = Enumerable.Range(1, File.ReadAllLines(path).Length).ToHashSet();
    }
}

// Seules les lignes mesurées comptent : un commentaire ou une accolade n'est ni couvert ni manqué.
var perFile = new List<(string File, int Covered, int Measured)>();
foreach (var (path, lines) in changed.Where(c => c.Key.EndsWith(".cs") || c.Key.EndsWith(".razor")))
{
    if (!coverage.TryGetValue(path, out var measured))
    {
        continue;
    }
    var measuredLines = lines.Where(measured.ContainsKey).ToList();
    if (measuredLines.Count > 0)
    {
        perFile.Add((path, measuredLines.Count(l => measured[l] > 0), measuredLines.Count));
    }
}
var totalMeasured = perFile.Sum(f => f.Measured);
var totalCovered = perFile.Sum(f => f.Covered);
if (totalMeasured == 0)
{
    summary.Add("lignes modifiées : aucune ligne mesurable.");
}
else
{
    var percent = totalCovered * 100.0 / totalMeasured;
    summary.Add($"lignes modifiées : {totalCovered}/{totalMeasured} couvertes ({percent:0.0} %, seuil {changedThreshold:0} %)");
    if (percent < changedThreshold)
    {
        var worst = perFile.OrderByDescending(f => f.Measured - f.Covered).Take(5)
            .Select(f => $"{f.File} ({f.Covered}/{f.Measured})");
        shortfalls.Add($"lignes modifiées couvertes à {percent:0.0} %, sous le seuil de {changedThreshold:0} %. Surtout : {string.Join(", ", worst)}.");
    }
}

foreach (var line in summary)
{
    Console.WriteLine($"coverage : {line}");
}
foreach (var shortfall in shortfalls)
{
    Console.Error.WriteLine($"coverage : {shortfall}");
}
return shortfalls.Count == 0 ? 0 : 1;

int Bail(string message)
{
    Console.Error.WriteLine($"coverage : {message}");
    return 2;
}

// null si git échoue : un échec ne doit jamais passer pour « conforme ».
static string? Git(params string[] gitArgs)
{
    var psi = new ProcessStartInfo("git", ["-c", "core.quotepath=off", .. gitArgs])
    {
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        StandardOutputEncoding = System.Text.Encoding.UTF8,
    };
    using var p = Process.Start(psi)!;
    // Lecture parallèle des deux flux, sinon un buffer plein peut bloquer le processus.
    var stderr = p.StandardError.ReadToEndAsync();
    var output = p.StandardOutput.ReadToEnd();
    stderr.Wait();
    p.WaitForExit();
    return p.ExitCode == 0 ? output : null;
}

// Garde du socle de CONSTRAINTS.md : cherche dans le diff les reculs du niveau de qualité.
// Usage : dotnet run scripts/FloorGuard.cs [-- --base <ref>]   (défaut : origin/main)
// Sortie : 0 propre, 1 violation du socle, 2 garde impossible à exécuter.
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

var baseRef = args is ["--base", var value] ? value : "origin/main";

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

var diff = Git("diff", "--unified=0", "--no-color", "--no-ext-diff", mergeBase, "--");
var untracked = Git("ls-files", "--others", "--exclude-standard");
if (diff is null || untracked is null)
{
    return Bail("impossible de lire le diff.");
}

// Lignes ajoutées et retirées, plus les fichiers supprimés.
var added = new List<Change>();
var removed = new List<Change>();
var deleted = new List<string>();
string file = "", oldFile = "";
var inHeader = false;
foreach (var line in diff.Split('\n'))
{
    if (line.StartsWith("diff "))
    {
        inHeader = true;
    }
    else if (line.StartsWith("@@"))
    {
        inHeader = false;
    }
    else if (inHeader)
    {
        if (line.StartsWith("--- "))
        {
            oldFile = PathOf(line[4..]);
        }
        else if (line.StartsWith("+++ "))
        {
            var newFile = PathOf(line[4..]);
            file = newFile == "/dev/null" ? oldFile : newFile;
            if (newFile == "/dev/null")
            {
                deleted.Add(file);
            }
        }
    }
    else if (line.StartsWith('+'))
    {
        added.Add(new Change(file, line[1..]));
    }
    else if (line.StartsWith('-'))
    {
        removed.Add(new Change(file, line[1..]));
    }
}

// Un fichier non suivi est entièrement ajouté (git diff ne le voit pas).
foreach (var path in untracked.Split('\n', StringSplitOptions.RemoveEmptyEntries))
{
    if (!File.Exists(path) || new FileInfo(path).Length > 1_000_000)
    {
        continue;
    }
    var content = File.ReadAllText(path);
    if (content.Contains('\0'))
    {
        continue;
    }
    added.AddRange(content.Split('\n').Select(l => new Change(path, l.TrimEnd('\r'))));
}

var findings = new List<Finding>();
void Flag(string rule, string where, string text) => findings.Add(new Finding(rule, where, text.Trim().Length > 120 ? text.Trim()[..120] : text.Trim()));

var suppression = new Regex(@"#pragma\s+warning\s+disable|#nullable\s+disable|SuppressMessage|ExcludeFromCodeCoverage|ReSharper\s+disable|deno-lint-ignore|@ts-ignore|@ts-nocheck|@ts-expect-error|nosemgrep|gitleaks:allow");
var editorConfigSilence = new Regex(@"severity\s*=\s*(none|silent|suggestion)");
var projectSilence = new Regex(@"<NoWarn>|TreatWarningsAsErrors>\s*false|WarningsNotAsErrors|<Nullable>\s*disable");
var stub = new Regex(@"throw new NotImplementedException|throw new Error\(['""]Not implemented|catch\s*(\([^)]*\))?\s*\{\s*\}");
var skip = new Regex(@"\bSkip\s*=|Assert\.Skip|SkipUnless|SkipWhen|Deno\.test\.ignore|ignore:\s*true|\bskip\s*\(", RegexOptions.IgnoreCase);

// Silence d'un vérificateur, travail inachevé, test rendu plus facile.
foreach (var (changedFile, text) in added.Where(c => IsCode(c.File)))
{
    if (suppression.IsMatch(text))
    {
        Flag("silenced-checker", changedFile, text);
    }
    if (changedFile.EndsWith(".editorconfig") && editorConfigSilence.IsMatch(text))
    {
        Flag("silenced-checker", changedFile, text);
    }
    if (IsProject(changedFile) && projectSilence.IsMatch(text))
    {
        Flag("silenced-checker", changedFile, text);
    }
    if (stub.IsMatch(text))
    {
        Flag("unfinished-work", changedFile, text);
    }
    if (IsTest(changedFile) && skip.IsMatch(text))
    {
        Flag("test-made-easier", changedFile, text);
    }
}

// Tests et assertions en moins au net, par langage, sur tout le diff :
// un test déplacé d'un fichier à un autre (migration) ne compte pas comme perdu.
var testDeclaration = new Regex(@"\[(Fact|Theory)\b|Deno\.test\(|\bselect\s+plan\s*\(|^\s*plan\s*\(", RegexOptions.IgnoreCase);
foreach (var language in new[] { ".cs", ".ts", ".sql" })
{
    var removedTests = removed.Where(c => IsTest(c.File) && IsCode(c.File) && c.File.EndsWith(language)).ToList();
    var addedTests = added.Where(c => IsTest(c.File) && IsCode(c.File) && c.File.EndsWith(language)).ToList();
    var measures = new (string Rule, Regex Pattern, string Label)[]
    {
        ("test-removed", testDeclaration, "test(s)"),
        ("assertion-removed", AssertionPattern(language), "assertion(s)"),
    };
    foreach (var (rule, pattern, label) in measures)
    {
        var net = removedTests.Count(c => pattern.IsMatch(c.Text)) - addedTests.Count(c => pattern.IsMatch(c.Text));
        if (net > 0)
        {
            var mostAffected = removedTests.Where(c => pattern.IsMatch(c.Text)).GroupBy(c => c.File)
                .OrderByDescending(g => g.Count()).Take(3).Select(g => Path.GetFileName(g.Key));
            Flag(rule, $"tests {language}", $"{net} {label} en moins au net (surtout {string.Join(", ", mostAffected)})");
        }
    }
}

// CONSTRAINTS.md : une règle affaiblie, supprimée ou une exception ajoutée.
// À sa création (absent de la base), il n'y a rien à affaiblir.
const string constraints = "CONSTRAINTS.md";
if (deleted.Contains(constraints))
{
    Flag("constraints-deleted", constraints, "fichier supprimé");
}
if (Git("cat-file", "-e", $"{mergeBase}:{constraints}") is not null)
{
    var removedRules = removed.Where(c => c.File == constraints && RuleKey(c.Text) is not null).ToList();
    var addedRules = added.Where(c => c.File == constraints && RuleKey(c.Text) is not null).ToList();
    foreach (var before in removedRules)
    {
        var after = addedRules.FirstOrDefault(c => RuleKey(c.Text) == RuleKey(before.Text));
        if (after is null)
        {
            if (!IsException(before.Text))
            {
                Flag("rule-removed", constraints, before.Text);
            }
            continue;
        }
        var verdict = IsException(before.Text) ? ExceptionVerdict(before.Text, after.Text) : RuleVerdict(before.Text, after.Text);
        if (verdict is not null)
        {
            Flag(verdict, constraints, $"{before.Text.Trim()}  ->  {after.Text.Trim()}");
        }
    }
    foreach (var rule in addedRules.Where(c => IsException(c.Text) && !removedRules.Any(r => RuleKey(r.Text) == RuleKey(c.Text))))
    {
        Flag("new-exception", constraints, rule.Text);
    }
}

if (findings.Count == 0)
{
    Console.WriteLine("floor-guard : propre.");
    return 0;
}
Console.Error.WriteLine($"floor-guard : {findings.Count} violation(s) du socle.");
foreach (var f in findings)
{
    Console.Error.WriteLine($"  [{f.Rule}] {f.File} : {f.Text}");
}
Console.Error.WriteLine("\nChacune est un recul du niveau de qualité : corriger le code, ou passer par une exception tracée dans CONSTRAINTS.md.");
return 1;

int Bail(string message)
{
    Console.Error.WriteLine($"floor-guard : {message}");
    return 2;
}

// null si git échoue : un échec ne doit jamais passer pour « propre ».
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

static string PathOf(string header) => header.StartsWith("a/") || header.StartsWith("b/") ? header[2..] : header;

static bool IsProject(string path) => path.EndsWith(".csproj") || path.EndsWith(".props") || path.EndsWith(".targets");

// Le garde lui-même contient les motifs qu'il cherche.
static bool IsCode(string path) =>
    path != "scripts/FloorGuard.cs"
    && (path.EndsWith(".cs") || path.EndsWith(".razor") || path.EndsWith(".ts") || path.EndsWith(".sql")
        || path.EndsWith(".editorconfig") || IsProject(path));

static bool IsTest(string path) =>
    path.StartsWith("tests/") || path.StartsWith("supabase/tests/") || path.EndsWith(".test.ts");

static Regex AssertionPattern(string language) => language == ".sql"
    ? new Regex(@"\b(is|isnt|ok|throws_ok|lives_ok|results_eq|results_ne|set_eq|bag_eq|is_empty|isnt_empty|matches|cmp_ok|has_\w+|hasnt_\w+|policies_are|function_returns|col_\w+)\s*\(", RegexOptions.IgnoreCase)
    : new Regex(@"\bAssert\.\w+|\bExpect\s*\(|\bassert\w*\(|\bexpect\(");

// Une règle est une puce de socle ou une ligne de tableau, repérée par son texte avant « : » ou sa première cellule.
static string? RuleKey(string text)
{
    var s = text.Trim();
    if (s.StartsWith('|'))
    {
        var cells = s.Split('|').Select(c => c.Trim()).Where(c => c.Length > 0).ToArray();
        string[] headers = ["Dimension", "Métrique", "ID"];
        return cells.Length == 0 || cells[0].All(ch => ch is '-' or ':') || headers.Contains(cells[0]) ? null : cells[0];
    }
    return s.StartsWith("- ") ? s[2..].Split(':')[0].Trim() : null;
}

static bool IsException(string text) => Regex.IsMatch(text.Trim(), @"^\|\s*[WE]\d+\s*\|");

static string? ExceptionVerdict(string before, string after)
{
    var oldExpiry = Regex.Matches(before, @"\d{4}-\d{2}-\d{2}").LastOrDefault()?.Value;
    var newExpiry = Regex.Matches(after, @"\d{4}-\d{2}-\d{2}").LastOrDefault()?.Value;
    return oldExpiry is not null && newExpiry is not null && string.CompareOrdinal(newExpiry, oldExpiry) > 0 ? "exception-extended" : null;
}

// Seuils lus avec leur sens (minimum ou maximum) : baisser un minimum ou monter un maximum est un recul.
// Un seuil sans sens lisible (une mesure du jour, par exemple) est ignoré.
static string? RuleVerdict(string before, string after)
{
    if (before.Contains("bloque", StringComparison.OrdinalIgnoreCase) && !after.Contains("bloque", StringComparison.OrdinalIgnoreCase))
    {
        return "mode-weakened";
    }
    var oldDeadline = Regex.Match(before, @"jusqu'au\W*(\d{4}-\d{2}-\d{2})").Groups[1].Value;
    var newDeadline = Regex.Match(after, @"jusqu'au\W*(\d{4}-\d{2}-\d{2})").Groups[1].Value;
    if (oldDeadline.Length > 0 && newDeadline.Length > 0 && string.CompareOrdinal(newDeadline, oldDeadline) > 0)
    {
        return "deadline-extended";
    }
    var was = Thresholds(before);
    var now = Thresholds(after);
    foreach (var direction in new[] { "min", "max" })
    {
        var wasInDirection = was.Where(t => t.Direction == direction).ToList();
        var nowInDirection = now.Where(t => t.Direction == direction).ToList();
        for (var i = 0; i < wasInDirection.Count; i++)
        {
            if (i >= nowInDirection.Count)
            {
                return "threshold-removed";
            }
            if (direction == "min" ? nowInDirection[i].Value < wasInDirection[i].Value : nowInDirection[i].Value > wasInDirection[i].Value)
            {
                return "threshold-loosened";
            }
        }
    }
    return null;
}

static List<Threshold> Thresholds(string text)
{
    var clean = Regex.Replace(text, @"\d{4}-\d{2}-\d{2}", "");
    var result = new List<Threshold>();
    foreach (Match m in Regex.Matches(clean, @"\d+(?:\.\d+)?"))
    {
        var before = clean[Math.Max(0, m.Index - 24)..m.Index].ToLowerInvariant();
        var after = clean[(m.Index + m.Length)..Math.Min(clean.Length, m.Index + m.Length + 40)].ToLowerInvariant();
        var direction =
            Regex.IsMatch(before, @"(>=|≥|au moins|minimum|\bmin\b|pas moins de)\s*$") || Regex.IsMatch(after, @"^\s*\S*\s*(ou plus|ne doit pas baisser)") ? "min"
            : Regex.IsMatch(before, @"(<=|≤|au plus|maximum|\bmax\b|pas plus de)\s*$") || Regex.IsMatch(after, @"^\s*\S*\s*(ou moins|ne doit pas augmenter)") ? "max"
            : null;
        if (direction is not null)
        {
            result.Add(new Threshold(double.Parse(m.Value, CultureInfo.InvariantCulture), direction));
        }
    }
    // « Zéro » est un maximum de 0.
    result.AddRange(Regex.Matches(clean, @"\bz[ée]ro\b", RegexOptions.IgnoreCase).Select(_ => new Threshold(0, "max")));
    return result;
}

record Change(string File, string Text);

record Finding(string Rule, string File, string Text);

record Threshold(double Value, string Direction);

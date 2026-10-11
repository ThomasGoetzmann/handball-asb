// Dépendances de CONSTRAINTS.md : rien de niveau high ou supérieur (CVSS >= 7.0).
// osv-scanner sort en erreur pour toute vulnérabilité ; ce script ne retient que la gravité voulue.
// Usage : dotnet run scripts/OsvGate.cs -- <rapport osv-scanner au format json>...
// Sortie : 0 conforme, 1 vulnérabilité high ou supérieure, 2 rapport illisible.
using System.Globalization;
using System.Text.Json.Nodes;

const double highThreshold = 7.0;

if (args.Length == 0 || args.Any(a => !File.Exists(a)))
{
    Console.Error.WriteLine("osv-gate : rapport json introuvable.");
    return 2;
}

var blocking = new SortedSet<string>();
var others = new SortedSet<string>();
foreach (var path in args)
{
    JsonNode? report;
    try
    {
        report = JsonNode.Parse(File.ReadAllText(path));
    }
    catch (System.Text.Json.JsonException)
    {
        report = null;
    }
    if (report is null)
    {
        Console.Error.WriteLine($"osv-gate : rapport json illisible : {path}");
        return 2;
    }

    foreach (var result in report["results"]?.AsArray() ?? [])
    {
        foreach (var package in result?["packages"]?.AsArray() ?? [])
        {
            var name = $"{package?["package"]?["name"]} {package?["package"]?["version"]}";
            foreach (var group in package?["groups"]?.AsArray() ?? [])
            {
                var ids = string.Join(", ", group?["ids"]?.AsArray().Select(id => id?.GetValue<string>()) ?? []);
                var raw = group?["max_severity"]?.GetValue<string>();
                var known = double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var score);
                var line = $"{name} : {ids} (CVSS {(known ? raw : "inconnu")})";
                (known && score >= highThreshold ? blocking : others).Add(line);
            }
        }
    }
}

// Une gravité inconnue n'est pas assimilée à high : elle est signalée sans bloquer.
foreach (var line in others)
{
    Console.WriteLine($"osv-gate : sous le seuil ou gravité inconnue : {line}");
}
if (blocking.Count == 0)
{
    Console.WriteLine("osv-gate : aucune vulnérabilité high ou supérieure.");
    return 0;
}
foreach (var line in blocking)
{
    Console.Error.WriteLine($"osv-gate : high ou supérieur : {line}");
}
return 1;

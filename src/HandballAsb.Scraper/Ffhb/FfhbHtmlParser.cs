using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace HandballAsb.Scraper.Ffhb;

/// <summary>
/// Extraction du JSON server-rendered des pages de compétition FFHB (research §1.1/§1.2) : les
/// données utiles sont sérialisées dans l'attribut <c>attributes</c> d'un
/// <c>&lt;smartfire-component&gt;</c>, pas dans du HTML/DOM exploitable par sélecteur. Pure — ne
/// fait aucun appel réseau, prend le HTML déjà téléchargé en entrée.
/// </summary>
public static class FfhbHtmlParser
{
    private static readonly Regex ComponentRegex = new(
        @"<smartfire-component\s+name='(?<name>[^']+)'\s+attributes=""(?<attrs>.*?)""\s*>",
        RegexOptions.Singleline | RegexOptions.Compiled);

    /// <summary>JSON (déjà décodé des entités HTML) porté par le composant nommé, ou null s'il est absent de la page.</summary>
    public static string? ExtractComponentAttributes(string html, string componentName)
    {
        foreach (Match match in ComponentRegex.Matches(html))
        {
            if (match.Groups["name"].Value == componentName)
            {
                return WebUtility.HtmlDecode(match.Groups["attrs"].Value);
            }
        }

        return null;
    }

    public static RencontreListPayload ParseRencontreList(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var poule = root.GetProperty("poule");

        if (!poule.TryGetProperty("ext_pouleId", out var extPouleIdElement) || extPouleIdElement.GetString() is not { } extPouleId)
        {
            throw new FfhbScrapingException("poule.ext_pouleId manquant dans le JSON rencontre-list.");
        }

        // `journees` est elle-même une chaîne JSON imbriquée (research §1.2) — un tableau d'objets
        // {journee_numero, date_debut, date_fin} dont seule la longueur nous intéresse ici.
        if (!poule.TryGetProperty("journees", out var journeesElement) || journeesElement.GetString() is not { } journeesJson)
        {
            throw new FfhbScrapingException("poule.journees manquant dans le JSON rencontre-list.");
        }
        using var journeesDocument = JsonDocument.Parse(journeesJson);
        var journeeCount = journeesDocument.RootElement.GetArrayLength();

        var rencontres = new List<FfhbRencontre>();
        if (root.TryGetProperty("rencontres", out var rencontresElement))
        {
            foreach (var rencontre in rencontresElement.EnumerateArray())
            {
                rencontres.Add(new FfhbRencontre(
                    ExtRencontreId: rencontre.GetProperty("ext_rencontreId").GetString()
                        ?? throw new FfhbScrapingException("rencontre.ext_rencontreId manquant."),
                    Date: ParseDate(rencontre.GetProperty("date")),
                    Equipe1Libelle: rencontre.GetProperty("equipe1Libelle").GetString() ?? "",
                    Equipe2Libelle: rencontre.GetProperty("equipe2Libelle").GetString() ?? ""));
            }
        }

        return new RencontreListPayload(extPouleId, journeeCount, rencontres);
    }

    private static DateTimeOffset? ParseDate(JsonElement dateElement) =>
        dateElement.ValueKind == JsonValueKind.String
            ? DateTimeOffset.Parse(dateElement.GetString()!, CultureInfo.InvariantCulture)
            : null;
}

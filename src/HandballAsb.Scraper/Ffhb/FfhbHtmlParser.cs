using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace HandballAsb.Scraper.Ffhb;

/// <summary>
/// Extraction du JSON server-rendered des pages de compétition FFHB (research §1.1/§1.2) : les
/// données utiles sont sérialisées dans l'attribut <c>attributes</c> d'un
/// <c>&lt;smartfire-component&gt;</c>, pas dans du HTML/DOM exploitable par sélecteur.
/// Pure — ne fait aucun appel réseau, prend le HTML déjà téléchargé en entrée.
/// </summary>
public static class FfhbHtmlParser
{
    private static readonly Regex ComponentRegex = new(
        @"<smartfire-component\s+name='(?<name>[^']+)'\s+attributes=""(?<attrs>.*?)""\s*>",
        RegexOptions.Singleline | RegexOptions.Compiled);

    // Exige un offset explicite en fin de date ("Z" ou "+02:00"/"-01:00"). Research §1.4 : la
    // fiche de match sert par ailleurs une variante naïve (UTC implicite) — piège documenté qu'on
    // refuse plutôt que de deviner un fuseau.
    private static readonly Regex ExplicitOffsetRegex = new(@"(Z|[+-]\d{2}:\d{2})$", RegexOptions.Compiled);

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

        var extPouleId = RequireStringProperty(poule, "ext_pouleId");
        var journees = ParseJournees(poule);

        var rencontres = new List<FfhbRencontre>();
        if (root.TryGetProperty("rencontres", out var rencontresElement))
        {
            foreach (var rencontre in rencontresElement.EnumerateArray())
            {
                rencontres.Add(new FfhbRencontre(
                    ExtRencontreId: RequireStringProperty(rencontre, "ext_rencontreId"),
                    Date: ParseDate(rencontre.GetProperty("date")),
                    Equipe1Libelle: RequireStringProperty(rencontre, "equipe1Libelle"),
                    Equipe2Libelle: RequireStringProperty(rencontre, "equipe2Libelle"),
                    JourneeNumero: int.Parse(RequireStringProperty(rencontre, "journeeNumero"), CultureInfo.InvariantCulture)));
            }
        }

        return new RencontreListPayload(extPouleId, journees.Count, journees, rencontres);
    }

    /// <summary>
    /// Toutes les poules de la Compétition (issue #157) — contrairement à <c>poule</c> dans
    /// <see cref="ParseRencontreList"/>, qui ne porte que la poule sélectionnée par l'URL courante.
    /// </summary>
    public static IReadOnlyList<FfhbPoule> ParsePouleSelector(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (!root.TryGetProperty("poules", out var poulesElement))
        {
            throw new FfhbScrapingException("Propriété « poules » manquante dans le JSON poule-selector.");
        }

        var poules = poulesElement.EnumerateArray()
            .Select(poule =>
            {
                var journees = ParseJournees(poule);
                return new FfhbPoule(
                    RequireStringProperty(poule, "id"),
                    RequireStringProperty(poule, "ext_pouleId"),
                    journees.Count,
                    journees);
            })
            .ToList();

        return poules.Count > 0
            ? poules
            : throw new FfhbScrapingException("Aucune poule trouvée dans le JSON poule-selector.");
    }

    /// <summary>
    /// Toutes les équipes de la Compétition, toutes poules confondues (issue #157) — sert à
    /// retrouver la ou les poules où joue le club, sans avoir à requêter chaque poule à l'aveugle.
    /// </summary>
    public static IReadOnlyList<FfhbEquipe> ParseCalendarButtonEquipes(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (!root.TryGetProperty("equipes", out var equipesElement))
        {
            throw new FfhbScrapingException("Propriété « equipes » manquante dans le JSON calendar-button.");
        }

        return equipesElement.EnumerateArray()
            .Select(equipe => new FfhbEquipe(
                RequireStringProperty(equipe, "libelle"),
                RequireStringProperty(equipe, "pouleId")))
            .ToList();
    }

    // `journees` est elle-même une chaîne JSON imbriquée (research §1.2) — un tableau d'objets
    // {journee_numero, date_debut, date_fin} : la fenêtre de dates de chaque journée de la saison,
    // fixée par la FFHB même sans Match encore daté (Journée, CONTEXT.md, issue #158).
    private static List<FfhbJournee> ParseJournees(JsonElement pouleElement)
    {
        var journeesJson = RequireStringProperty(pouleElement, "journees");
        using var journeesDocument = JsonDocument.Parse(journeesJson);
        return journeesDocument.RootElement.EnumerateArray()
            .Select(journee => new FfhbJournee(
                Numero: RequireIntProperty(journee, "journee_numero"),
                DateDebut: RequireDateProperty(journee, "date_debut"),
                DateFin: RequireDateProperty(journee, "date_fin")))
            .ToList();
    }

    private static DateTimeOffset? ParseDate(JsonElement dateElement)
    {
        if (dateElement.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var raw = dateElement.GetString()!;
        if (!ExplicitOffsetRegex.IsMatch(raw))
        {
            throw new FfhbScrapingException($"rencontre.date sans offset explicite (piège naïf/UTC connu, research §1.4) : « {raw} ».");
        }

        return DateTimeOffset.Parse(raw, CultureInfo.InvariantCulture);
    }

    // Échoue bruyamment plutôt que de dégrader silencieusement une valeur métier (research §5.3 :
    // alerter en cas de rupture de schéma, jamais écrire de données vides/fausses).
    private static string RequireStringProperty(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var value) && value.GetString() is { } stringValue
            ? stringValue
            : throw new FfhbScrapingException($"Propriété « {propertyName} » manquante ou nulle dans le JSON FFHB.");

    // `journee_numero` (poule.journees) est un nombre JSON brut, contrairement à `journeeNumero`
    // (rencontre) qui est une chaîne — deux composants FFHB différents, deux sérialisations.
    private static int RequireIntProperty(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.Number
            ? value.GetInt32()
            : throw new FfhbScrapingException($"Propriété « {propertyName} » manquante ou non numérique dans le JSON FFHB.");

    private static DateTime RequireDateProperty(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var value) && value.GetString() is { } stringValue
            ? DateTime.ParseExact(stringValue, "yyyy-MM-dd", CultureInfo.InvariantCulture)
            : throw new FfhbScrapingException($"Propriété « {propertyName} » manquante ou nulle dans le JSON FFHB.");
}

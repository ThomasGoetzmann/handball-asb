using System.Net;
using System.Text;

namespace HandballAsb.Web.AppFeatures;

/// <summary>
/// Liste des fonctionnalités affichée en bas de la page « À propos » (issue #115).
/// </summary>
public sealed class AppFeaturesService
{
    private readonly HttpClient _httpClient;

    public AppFeaturesService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    /// <summary>
    /// Charge <c>wwwroot/features.txt</c>, mis à jour manuellement au fil des tickets livrant une
    /// fonctionnalité visible. Fallback silencieux (liste vide) si absent, comme le fallback "dev"
    /// de <see cref="AppVersion.AppVersionService"/>.
    /// </summary>
    public async Task<IReadOnlyList<FeatureSection>> LoadFeaturesAsync()
    {
        string? content;
        try
        {
            content = await _httpClient.GetStringAsync("features.txt");
        }
        catch (HttpRequestException)
        {
            content = null;
        }

        return ParseFeatures(content);
    }

    /// <summary>
    /// Découpe le contenu de <c>wwwroot/features.txt</c> en sections (une ligne <c>{'#'} Nom</c>
    /// démarre une section, les lignes suivantes en sont les fonctionnalités). Pure — testée
    /// directement en unitaire.
    /// </summary>
    internal static IReadOnlyList<FeatureSection> ParseFeatures(string? content)
    {
        if (string.IsNullOrEmpty(content))
        {
            return [];
        }

        var lines = content.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        var sections = new List<FeatureSection>();
        string? currentName = null;
        List<string> currentFeatures = [];

        foreach (var line in lines)
        {
            if (line.StartsWith('#'))
            {
                if (currentName is not null)
                {
                    sections.Add(new FeatureSection(currentName, currentFeatures));
                }

                currentName = line[1..].Trim();
                currentFeatures = [];
            }
            else if (currentName is not null)
            {
                currentFeatures.Add(line);
            }
        }

        if (currentName is not null)
        {
            sections.Add(new FeatureSection(currentName, currentFeatures));
        }

        return sections;
    }

    /// <summary>
    /// Convertit les <c>**gras**</c> d'une fonctionnalité en <c>&lt;strong&gt;</c>, seul style
    /// markdown supporté dans <c>wwwroot/features.txt</c>. Le reste du texte est échappé pour un
    /// affichage sûr en HTML.
    /// </summary>
    internal static string RenderFeatureHtml(string feature)
    {
        var parts = feature.Split("**");
        var html = new StringBuilder();

        for (var i = 0; i < parts.Length; i++)
        {
            var encoded = WebUtility.HtmlEncode(parts[i]);
            html.Append(i % 2 == 1 ? $"<strong>{encoded}</strong>" : encoded);
        }

        return html.ToString();
    }
}

/// <summary>
/// Une section de la liste des fonctionnalités (ex. « Joueurs », « Entraîneurs », « Autres »),
/// affichée sur la page « À propos » (issue #115).
/// </summary>
public sealed record FeatureSection(string Name, IReadOnlyList<string> Features);

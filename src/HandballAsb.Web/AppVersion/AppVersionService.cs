using System.Net.Http.Json;

namespace HandballAsb.Web.AppVersion;

/// <summary>
/// Version de l'app affichée en lecture seule dans les Préférences (issue #106), pour identifier
/// facilement la version utilisée par un Utilisateur (support/debug).
/// </summary>
public sealed class AppVersionService
{
    private readonly HttpClient _httpClient;

    public AppVersionService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    /// <summary>
    /// Charge <c>wwwroot/build-info.json</c> (généré par le workflow de déploiement, cf.
    /// azure-static-web-apps-*.yml) et retourne le libellé à afficher. Absent en exécution
    /// locale (pas de déploiement) — fallback "dev" plutôt qu'une erreur, ce n'est pas un cas
    /// exceptionnel.
    /// </summary>
    public async Task<string> LoadLabelAsync()
    {
        BuildInfo? buildInfo;
        try
        {
            buildInfo = await _httpClient.GetFromJsonAsync<BuildInfo>("build-info.json");
        }
        catch (HttpRequestException)
        {
            buildInfo = null;
        }

        return FormatVersionLabel(buildInfo?.Commit, buildInfo?.DeployedAt);
    }

    /// <summary>
    /// Formate le libellé affiché à partir du hash de commit court et de la date de déploiement.
    /// Pure — testée directement en unitaire.
    /// </summary>
    internal static string FormatVersionLabel(string? commit, string? deployedAt)
    {
        if (string.IsNullOrWhiteSpace(commit))
        {
            return "commit : dev";
        }

        return string.IsNullOrWhiteSpace(deployedAt)
            ? $"commit : {commit}"
            : $"commit : {commit} — {deployedAt}";
    }

    private sealed record BuildInfo(string? Commit, string? DeployedAt);
}

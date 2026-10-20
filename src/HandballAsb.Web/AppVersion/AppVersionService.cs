using System.Net.Http.Json;
using Microsoft.JSInterop;

namespace HandballAsb.Web.AppVersion;

/// <summary>
/// Version de l'app affichée en lecture seule dans les Préférences (issue #106), pour identifier
/// facilement la version utilisée par un Utilisateur (support/debug).
/// </summary>
public sealed class AppVersionService
{
    private readonly HttpClient _httpClient;
    private readonly AppUpdateInterop _appUpdateInterop;

    public AppVersionService(HttpClient httpClient, AppUpdateInterop appUpdateInterop)
    {
        _httpClient = httpClient;
        _appUpdateInterop = appUpdateInterop;
    }

    /// <summary>
    /// Charge <c>wwwroot/build-info.json</c> (généré par le workflow de déploiement, cf.
    /// azure-static-web-apps-*.yml) et retourne le libellé à afficher. Absent en exécution
    /// locale (pas de déploiement) — fallback "dev" plutôt qu'une erreur, ce n'est pas un cas
    /// exceptionnel.
    /// </summary>
    public Task<string> LoadLabelAsync() => LoadLabelAsync("build-info.json");

    /// <summary>Demande au service worker s'il existe une nouvelle version de l'app (issue #210).</summary>
    public async Task<UpdateCheckResult> CheckForUpdateAsync()
    {
        bool? hasWaitingWorker;
        try
        {
            hasWaitingWorker = await _appUpdateInterop.CheckForUpdateAsync();
        }
        catch (JSException)
        {
            // Hors ligne : registration.update() échoue, ce n'est pas un cas exceptionnel.
            hasWaitingWorker = null;
        }

        if (hasWaitingWorker is null)
        {
            return new UpdateCheckResult.Unavailable();
        }

        if (hasWaitingWorker == false)
        {
            return new UpdateCheckResult.UpToDate();
        }

        // Le paramètre t ne correspond à aucune entrée du cache du service worker :
        // la requête part sur le réseau et lit la version déployée.
        var availableLabel = await LoadLabelAsync($"build-info.json?t={DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}");
        return new UpdateCheckResult.Available(availableLabel);
    }

    /// <summary>Active la nouvelle version détectée par <see cref="CheckForUpdateAsync"/> et recharge l'app.</summary>
    public Task ApplyUpdateAsync() => _appUpdateInterop.ApplyUpdateAsync();

    private async Task<string> LoadLabelAsync(string buildInfoUrl)
    {
        BuildInfo? buildInfo;
        try
        {
            buildInfo = await _httpClient.GetFromJsonAsync<BuildInfo>(buildInfoUrl);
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

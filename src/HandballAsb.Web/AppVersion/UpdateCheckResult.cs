namespace HandballAsb.Web.AppVersion;

/// <summary>Résultat de « Vérifier les mises à jour » sur la page À propos (issue #210).</summary>
public abstract record UpdateCheckResult
{
    private UpdateCheckResult()
    {
    }

    public sealed record UpToDate : UpdateCheckResult;

    /// <summary>Une nouvelle version est installée et attend d'être activée.</summary>
    public sealed record Available(string VersionLabel) : UpdateCheckResult;

    /// <summary>Pas de service worker (exécution locale) ou vérification échouée (hors ligne).</summary>
    public sealed record Unavailable : UpdateCheckResult;
}

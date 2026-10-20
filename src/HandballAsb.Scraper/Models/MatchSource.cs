namespace HandballAsb.Scraper.Models;

/// <summary>
/// Valeurs de la colonne `match.source` (CONTEXT.md : Match FFHB modifié).
/// Dupliqué dans HandballAsb.Web, qui n'a pas de projet commun avec le scraper.
/// </summary>
public static class MatchSource
{
    public const string FfhbScraping = "ffhb_scraping";
    public const string FfhbModifiedManually = "ffhb_modified_manually";
    public const string Manual = "manual";

    /// <summary>Un Match modifié ou créé à la main n'est jamais écrasé par la synchro (issues #7 et #207).</summary>
    public static bool IsProtectedFromSync(string source) => source != FfhbScraping;
}

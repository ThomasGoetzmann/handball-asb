namespace HandballAsb.Web.Models;

/// <summary>
/// Valeurs de la colonne `match.source` et règles qui en dépendent (CONTEXT.md : Match FFHB modifié, Tournoi).
/// Dupliqué dans HandballAsb.Scraper, qui n'a pas de projet commun avec l'app.
/// </summary>
public static class MatchSource
{
    public const string FfhbScraping = "ffhb_scraping";
    public const string FfhbModifiedManually = "ffhb_modified_manually";
    public const string Manual = "manual";

    /// <summary>Seul un Match créé à la main est supprimable : la synchro FFHB recréerait les autres.</summary>
    public static bool IsCreatedManually(string source) => source == Manual;

    /// <summary>Source après une modification à la main : un Match FFHB devient un Match FFHB modifié.</summary>
    public static string AfterManualUpdate(string source) => source == FfhbScraping ? FfhbModifiedManually : source;
}

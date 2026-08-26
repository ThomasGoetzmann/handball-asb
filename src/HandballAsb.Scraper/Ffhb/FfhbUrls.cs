using System.Text.RegularExpressions;

namespace HandballAsb.Scraper.Ffhb;

/// <summary>
/// Construction des URLs FFHB à partir de <c>competition.ffhb_url</c> (spec §6.1, research
/// §2.3/§5.5). Pure — aucune de ces méthodes ne fait d'appel réseau.
/// </summary>
public static class FfhbUrls
{
    private static readonly Regex TrailingIdRegex = new(@"-(\d+)/?$", RegexOptions.Compiled);
    private static readonly Regex RencontreIdRegex = new(@"rencontre-(\d+)", RegexOptions.Compiled);

    /// <summary>
    /// L'ext_competitionId FFHB est le suffixe numérique du slug de la page de compétition
    /// (ex. ".../67-02-2e-division-territoriale-masculins-32548/" → "32548").
    /// </summary>
    public static string ExtractCompetitionId(string competitionUrl)
    {
        var match = TrailingIdRegex.Match(competitionUrl);
        return match.Success
            ? match.Groups[1].Value
            : throw new FfhbScrapingException($"Impossible d'extraire l'ext_competitionId de « {competitionUrl} ».");
    }

    /// <summary>Flux iCal officiel (research §2.3) — ne liste que les Matchs déjà datés.</summary>
    public static string BuildIcsUrl(string extCompetitionId, string extStructureId) =>
        $"https://competition-calendar.ffhandball.fr/c-{extCompetitionId}/s-{extStructureId}.ics";

    /// <summary>Page HTML d'une journée précise de la poule (research §1.3).</summary>
    public static string BuildJourneeUrl(string competitionUrl, string extPouleId, int journeeNumber) =>
        $"{competitionUrl.TrimEnd('/')}/poule-{extPouleId}/journee-{journeeNumber}/";

    /// <summary>Extrait l'ext_rencontreId porté par l'URL de fiche de match d'un événement iCal.</summary>
    public static string? ExtractRencontreId(string? url)
    {
        if (url is null)
        {
            return null;
        }

        var match = RencontreIdRegex.Match(url);
        return match.Success ? match.Groups[1].Value : null;
    }
}

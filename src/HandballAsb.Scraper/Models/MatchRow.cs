using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace HandballAsb.Scraper.Models;

/// <summary>
/// Table `public.match` (issue #7) — écrite ici en upsert (clé `ext_match_id`, issue #13).
/// Voir aussi HandballAsb.Web.Models.MatchRow (lecture côté app) : mêmes colonnes, dupliqué
/// volontairement pour garder le scraper indépendant du projet web (déploiements distincts, issue #3).
/// </summary>
[Table("match")]
public class MatchRow : BaseModel
{
    [PrimaryKey("id", false)]
    public Guid Id { get; set; }

    [Column("team_id")]
    public Guid TeamId { get; set; }

    [Column("competition_id")]
    public Guid CompetitionId { get; set; }

    [Column("starts_at")]
    public DateTime? StartsAt { get; set; }

    [Column("opponent")]
    public string? Opponent { get; set; }

    [Column("is_home")]
    public bool? IsHome { get; set; }

    [Column("location")]
    public string? Location { get; set; }

    // GPS FFHB (champ GEO, issue #113) : absent des Matchs manuels, back-fillé au prochain scrape
    // pour un Match déjà connu.
    [Column("location_lat")]
    public double? LocationLat { get; set; }

    [Column("location_lon")]
    public double? LocationLon { get; set; }

    [Column("ext_match_id")]
    public string? ExtMatchId { get; set; }

    // Journée FFHB (issue #158) : nul pour un Match manuel, jamais écrit hors de la branche
    // source=ffhb_scraping de ScraperRunner.
    [Column("journee_numero")]
    public int? JourneeNumero { get; set; }

    [Column("estimated_window_start")]
    public DateTime? EstimatedWindowStart { get; set; }

    [Column("estimated_window_end")]
    public DateTime? EstimatedWindowEnd { get; set; }

    // "ffhb_scraping" ou "manual" — voir GetManuallyLockedExtMatchIdsAsync : cette classe sert
    // aussi à LIRE des lignes existantes, où Source peut valoir "manual".
    [Column("source")]
    public string Source { get; set; } = string.Empty;
}

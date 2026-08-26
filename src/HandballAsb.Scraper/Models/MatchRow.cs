using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace HandballAsb.Scraper.Models;

/// <summary>
/// Table `public.match` (spec §3.1) — écrite ici en upsert (clé `ext_match_id`, spec §6.3),
/// toujours avec `source = "ffhb_scraping"`. Voir aussi HandballAsb.Web.Models.MatchRow (lecture
/// côté app) : mêmes colonnes, dupliqué volontairement pour garder le scraper indépendant du
/// projet web (déploiements distincts, spec §2).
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

    [Column("ext_match_id")]
    public string? ExtMatchId { get; set; }

    [Column("source")]
    public string Source { get; set; } = "ffhb_scraping";
}

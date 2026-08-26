using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace HandballAsb.Scraper.Models;

/// <summary>
/// Table `public.competition` (spec §3.1) — pilote le scraper (spec §6.3) : une ligne = une page
/// FFHB à scraper. Lecture seule ici, jamais écrite par le scraper.
/// </summary>
[Table("competition")]
public class CompetitionRow : BaseModel
{
    [PrimaryKey("id", false)]
    public Guid Id { get; set; }

    [Column("team_id")]
    public Guid TeamId { get; set; }

    [Column("label")]
    public string Label { get; set; } = string.Empty;

    [Column("ffhb_url")]
    public string? FfhbUrl { get; set; }
}

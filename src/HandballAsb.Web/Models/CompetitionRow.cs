using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace HandballAsb.Web.Models;

/// <summary>
/// Table `public.competition` (spec §3.1) — une Compétition FFHB (ex. SM1, SM2) dans laquelle
/// l'Équipe est engagée. Écriture strictement manuelle, jamais via l'app.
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

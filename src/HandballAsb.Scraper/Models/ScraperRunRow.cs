using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace HandballAsb.Scraper.Models;

/// <summary>
/// Table `public.scraper_run` (issue #120) — une ligne par exécution du scraper, pour afficher
/// "dernière mise à jour réussie" sur la page Administration sans dépendre de l'API GitHub Actions.
/// </summary>
[Table("scraper_run")]
public class ScraperRunRow : BaseModel
{
    [PrimaryKey("id", false)]
    public Guid Id { get; set; }

    [Column("ran_at", ignoreOnInsert: true)]
    public DateTime RanAt { get; set; }

    [Column("success")]
    public bool Success { get; set; }

    [Column("match_count")]
    public int MatchCount { get; set; }
}

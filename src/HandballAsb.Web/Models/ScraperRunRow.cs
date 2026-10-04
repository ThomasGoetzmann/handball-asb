using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace HandballAsb.Web.Models;

/// <summary>
/// Table `public.scraper_run` (issue #120) — une ligne par exécution du scraper FFHB, affichée
/// sur la page Administration ("dernière mise à jour réussie le ...").
/// </summary>
[Table("scraper_run")]
public class ScraperRunRow : BaseModel
{
    [PrimaryKey("id", false)]
    public Guid Id { get; set; }

    [Column("ran_at")]
    public DateTime RanAt
    {
        get => _ranAt;
        set => _ranAt = value.FixPostgrestTimestamptz();
    }

    private DateTime _ranAt;

    [Column("success")]
    public bool Success { get; set; }
}

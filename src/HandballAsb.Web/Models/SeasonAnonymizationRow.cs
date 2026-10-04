using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace HandballAsb.Web.Models;

/// <summary>
/// Table `public.season_anonymization` (issue #117) — une ligne par exécution de l'Anonymisation
/// RGPD d'une Saison passée, pour l'audit (CONTEXT.md § Anonymisation).
/// </summary>
[Table("season_anonymization")]
public class SeasonAnonymizationRow : BaseModel
{
    [PrimaryKey("id", false)]
    public Guid Id { get; set; }

    [Column("season_start_date")]
    public DateTime SeasonStartDate { get; set; }

    [Column("performed_by")]
    public Guid PerformedBy { get; set; }

    [Column("performed_at")]
    public DateTime PerformedAt
    {
        get => _performedAt;
        set => _performedAt = value.FixPostgrestTimestamptz();
    }

    private DateTime _performedAt;
}

using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace HandballAsb.Web.Models;

/// <summary>
/// Table `public.training` (issue #7) — Entraînement daté ; les occurrences pas encore
/// matérialisées (aucune Réponse) n'ont pas de ligne ici, voir <c>TrainingService</c>.
/// </summary>
[Table("training")]
public class TrainingRow : BaseModel
{
    [PrimaryKey("id", false)]
    public Guid Id { get; set; }

    [Column("team_id")]
    public Guid TeamId { get; set; }

    [Column("starts_at")]
    public DateTime StartsAt
    {
        get => _startsAt;
        set => _startsAt = value.FixPostgrestTimestamptz();
    }

    private DateTime _startsAt;

    [Column("ends_at")]
    public DateTime EndsAt
    {
        get => _endsAt;
        set => _endsAt = value.FixPostgrestTimestamptz();
    }

    private DateTime _endsAt;

    // Voir TrainingSource.
    [Column("source")]
    public string Source { get; set; } = string.Empty;

    [Column("cancelled")]
    public bool Cancelled { get; set; }

    // Libellé facultatif, nul quand absent (voir TrainingService.NormalizeLabel).
    [Column("label")]
    public string? Label { get; set; }
}

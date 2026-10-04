using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace HandballAsb.Web.Models;

/// <summary>
/// Table `public.training_cancellation` (spec §3.1) — une ligne par plage annulée pour une
/// Équipe ; bloque la génération d'occurrences virtuelles dans la plage (spec §4).
/// </summary>
[Table("training_cancellation")]
public class TrainingCancellationRow : BaseModel
{
    [PrimaryKey("id", false)]
    public Guid Id { get; set; }

    [Column("team_id")]
    public Guid TeamId { get; set; }

    [Column("start_date")]
    public DateTime StartDate { get; set; }

    [Column("end_date")]
    public DateTime EndDate { get; set; }

    [Column("reason")]
    public string Reason { get; set; } = string.Empty;

    [Column("created_by")]
    public Guid CreatedBy { get; set; }

    [Column("created_at", ignoreOnInsert: true)]
    public DateTime CreatedAt
    {
        get => _createdAt;
        set => _createdAt = value.FixPostgrestTimestamptz();
    }

    private DateTime _createdAt;
}

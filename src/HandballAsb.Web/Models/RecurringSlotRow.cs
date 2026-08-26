using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace HandballAsb.Web.Models;

/// <summary>
/// Table `public.recurring_slot` (spec §3.1) — une ligne par créneau hebdomadaire
/// (ex. mardi + jeudi 20h00-22h00).
/// </summary>
[Table("recurring_slot")]
public class RecurringSlotRow : BaseModel
{
    [PrimaryKey("id", false)]
    public Guid Id { get; set; }

    [Column("team_id")]
    public Guid TeamId { get; set; }

    // 0 = dimanche (EXTRACT(DOW)), même convention que System.DayOfWeek.
    [Column("weekday")]
    public short Weekday { get; set; }

    [Column("start_time")]
    public TimeSpan StartTime { get; set; }

    [Column("end_time")]
    public TimeSpan EndTime { get; set; }
}

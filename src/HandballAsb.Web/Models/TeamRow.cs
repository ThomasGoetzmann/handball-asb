using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace HandballAsb.Web.Models;

/// <summary>
/// Table `public.team` (issue #7) — écriture strictement manuelle, jamais via l'app.
/// </summary>
[Table("team")]
public class TeamRow : BaseModel
{
    [PrimaryKey("id", false)]
    public Guid Id { get; set; }

    [Column("name")]
    public string Name { get; set; } = string.Empty;
}

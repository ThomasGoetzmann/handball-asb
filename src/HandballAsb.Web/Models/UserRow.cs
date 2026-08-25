using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace HandballAsb.Web.Models;

/// <summary>
/// Table `public.user` (spec §3.1) — 1:1 avec auth.users, pas de table `profiles` séparée.
/// </summary>
[Table("user")]
public class UserRow : BaseModel
{
    [PrimaryKey("id")]
    public Guid Id { get; set; }

    [Column("display_name")]
    public string DisplayName { get; set; } = string.Empty;

    [Column("is_admin")]
    public bool IsAdmin { get; set; }
}

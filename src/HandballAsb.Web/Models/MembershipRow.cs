using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace HandballAsb.Web.Models;

/// <summary>
/// Table `public.membership` (spec §3.1) — le lien Utilisateur ↔ Équipe, avec Rôle.
/// </summary>
[Table("membership")]
public class MembershipRow : BaseModel
{
    [PrimaryKey("id", false)]
    public Guid Id { get; set; }

    [Column("user_id")]
    public Guid UserId { get; set; }

    [Column("team_id")]
    public Guid TeamId { get; set; }

    [Column("role_id")]
    public Guid RoleId { get; set; }

    // null = Adhésion active (spec §3.1).
    [Column("end_date")]
    public DateTime? EndDate { get; set; }
}

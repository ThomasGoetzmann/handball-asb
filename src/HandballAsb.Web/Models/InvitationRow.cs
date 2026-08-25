using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace HandballAsb.Web.Models;

/// <summary>
/// Table `public.invitation` (spec §3.1/§5) — un couple (Équipe, Rôle) en attente pour un email.
/// </summary>
[Table("invitation")]
public class InvitationRow : BaseModel
{
    [PrimaryKey("id", false)]
    public Guid Id { get; set; }

    [Column("email")]
    public string Email { get; set; } = string.Empty;

    [Column("team_id")]
    public Guid TeamId { get; set; }

    [Column("role")]
    public string Role { get; set; } = string.Empty;

    [Column("invited_display_name")]
    public string InvitedDisplayName { get; set; } = string.Empty;

    [Column("status")]
    public string Status { get; set; } = string.Empty;

    [Column("claimed_by_user_id")]
    public Guid? ClaimedByUserId { get; set; }
}

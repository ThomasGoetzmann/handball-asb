using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace HandballAsb.Web.Models;

/// <summary>
/// Table `public.user_role` (issue #155/RBAC) — Rôles globaux au Club (Bénévole/Responsable/Admin),
/// remplace `user.is_admin`. Pas d'Adhésion associée : ces Rôles ne sont jamais scopés à une Équipe.
/// </summary>
[Table("user_role")]
public class UserRoleRow : BaseModel
{
    [PrimaryKey("id", false)]
    public Guid Id { get; set; }

    [Column("user_id")]
    public Guid UserId { get; set; }

    [Column("role_id")]
    public Guid RoleId { get; set; }
}

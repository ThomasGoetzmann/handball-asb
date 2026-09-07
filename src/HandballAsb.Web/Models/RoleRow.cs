using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace HandballAsb.Web.Models;

/// <summary>
/// Table `public.role` (issue #155/RBAC) — les 5 Rôles (Joueur, Entraîneur, Bénévole,
/// Responsable, Admin). `name` porte la valeur technique (ex-colonne `membership.role`), pas le
/// libellé français.
/// </summary>
[Table("role")]
public class RoleRow : BaseModel
{
    [PrimaryKey("id", false)]
    public Guid Id { get; set; }

    [Column("name")]
    public string Name { get; set; } = string.Empty;

    [Column("scope_type")]
    public string ScopeType { get; set; } = string.Empty;
}

using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace HandballAsb.Web.Models;

/// <summary>
/// Table `public.user` (spec §3.1) — 1:1 avec auth.users, pas de table `profiles` séparée.
/// </summary>
[Table("user")]
public class UserRow : BaseModel
{
    // shouldInsert=true explicite : par défaut, PrimaryKeyAttribute suppose une PK générée par
    // Postgres et l'omet de l'INSERT.
    // Ici id = auth.uid(), fourni par le client, pas par Postgres :
    // sans ce flag, l'INSERT part sans id et la policy RLS échoue (testé, cf. issue #19).
    [PrimaryKey("id", true)]
    public Guid Id { get; set; }

    [Column("display_name")]
    public string DisplayName { get; set; } = string.Empty;

    [Column("is_admin")]
    public bool IsAdmin { get; set; }

    // Blocage (CONTEXT.md) : posé/retiré uniquement par un Admin, via l'Edge Function set-user-blocked.
    [Column("blocked")]
    public bool Blocked { get; set; }
}

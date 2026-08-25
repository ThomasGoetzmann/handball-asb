using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace HandballAsb.Web.Models;

/// <summary>
/// Table `public.user` (spec §3.1) — 1:1 avec auth.users, pas de table `profiles` séparée.
/// </summary>
[Table("user")]
public class UserRow : BaseModel
{
    // shouldInsert=true explicite : par défaut PrimaryKeyAttribute suppose une PK générée par la
    // base (gen_random_uuid()) et l'omet de l'INSERT — mais ici id = auth.uid(), fourni par le
    // client, jamais généré par Postgres. Sans ce flag, l'INSERT part sans id, et la policy
    // RLS (id = auth.uid()) échoue avec un id NULL — testé empiriquement, cf. issue #19.
    [PrimaryKey("id", true)]
    public Guid Id { get; set; }

    [Column("display_name")]
    public string DisplayName { get; set; } = string.Empty;

    [Column("is_admin")]
    public bool IsAdmin { get; set; }
}

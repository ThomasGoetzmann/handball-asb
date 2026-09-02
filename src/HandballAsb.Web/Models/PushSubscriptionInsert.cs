using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace HandballAsb.Web.Models;

/// <summary>
/// DTO d'insertion pour `public.push_subscriptions` (issue #101) — sans l'`id` qui doit être
/// généré par PostgreSQL via `gen_random_uuid()`.
/// </summary>
[Table("push_subscriptions")]
public class PushSubscriptionInsert : BaseModel
{
    [Column("user_id")]
    public Guid UserId { get; set; }

    [Column("endpoint")]
    public string Endpoint { get; set; } = string.Empty;

    [Column("p256dh")]
    public string P256dh { get; set; } = string.Empty;

    [Column("auth")]
    public string Auth { get; set; } = string.Empty;
}

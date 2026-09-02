using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace HandballAsb.Web.Models;

/// <summary>
/// Table `public.push_subscriptions` (issue #101) — abonnement Web Push d'un Utilisateur.
/// </summary>
[Table("push_subscriptions")]
public class PushSubscriptionRow : BaseModel
{
    [PrimaryKey("id", true)]
    public Guid? Id { get; set; }

    [Column("user_id")]
    public Guid UserId { get; set; }

    [Column("endpoint")]
    public string Endpoint { get; set; } = string.Empty;

    [Column("p256dh")]
    public string P256dh { get; set; } = string.Empty;

    [Column("auth")]
    public string Auth { get; set; } = string.Empty;
}

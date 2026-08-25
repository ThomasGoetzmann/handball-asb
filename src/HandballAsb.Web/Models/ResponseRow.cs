using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace HandballAsb.Web.Models;

/// <summary>
/// Table `public.response` (spec §3.1) — l'état d'un participant vis-à-vis d'un Rdv.
/// "Sans réponse" = absence de ligne, jamais une valeur stockée (voir CONTEXT.md).
/// </summary>
[Table("response")]
public class ResponseRow : BaseModel
{
    [PrimaryKey("id", false)]
    public Guid Id { get; set; }

    [Column("user_id")]
    public Guid UserId { get; set; }

    [Column("training_id")]
    public Guid? TrainingId { get; set; }

    [Column("match_id")]
    public Guid? MatchId { get; set; }

    // "present" ou "absent" (spec CONTEXT.md — deux valeurs seulement).
    [Column("value")]
    public string Value { get; set; } = string.Empty;

    // null = auto-déclaré. Toujours null ici : la saisie pour un tiers est hors scope (#20).
    [Column("entered_by_user_id")]
    public Guid? EnteredByUserId { get; set; }

    [Column("responded_at")]
    public DateTime RespondedAt { get; set; }
}

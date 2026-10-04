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

    // Nullable depuis l'Anonymisation RGPD (issue #117) : NULL = Réponse anonymisée
    // (voir AnonToken), jamais le cas pour une Réponse de la Saison en cours.
    [Column("user_id")]
    public Guid? UserId { get; set; }

    [Column("training_id")]
    public Guid? TrainingId { get; set; }

    [Column("match_id")]
    public Guid? MatchId { get; set; }

    // "present" ou "absent" (voir CONTEXT.md).
    [Column("value")]
    public string Value { get; set; } = string.Empty;

    // null = auto-déclaré. Toujours null ici : la saisie pour un tiers est hors scope (#20).
    [Column("entered_by_user_id")]
    public Guid? EnteredByUserId { get; set; }

    [Column("responded_at")]
    public DateTime RespondedAt
    {
        get => _respondedAt;
        set => _respondedAt = value.FixPostgrestTimestamptz();
    }

    private DateTime _respondedAt;

    // Jeton anonyme (issue #117) : posé uniquement à l'Anonymisation, en même temps que UserId/
    // EnteredByUserId sont mis à NULL. Stable seulement pour l'exécution qui l'a posé (CONTEXT.md).
    [Column("anon_token")]
    public Guid? AnonToken { get; set; }
}

using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace HandballAsb.Web.Models;

/// <summary>
/// Table `public.match_selection` (CONTEXT.md § Sélection, issue #119) — le sous-ensemble des
/// Réponses Présent à un Match retenu par l'Entraîneur pour l'équipe qui joue. ResponseId unique :
/// au plus une ligne par Réponse, supprimée avec elle (FK ON DELETE CASCADE) si elle redevient
/// Sans réponse ; supprimée par le code applicatif (<see cref="Matches.MatchService.RespondAsync"/>)
/// si elle redevient Absent.
/// </summary>
[Table("match_selection")]
public class MatchSelectionRow : BaseModel
{
    [PrimaryKey("id", false)]
    public Guid Id { get; set; }

    [Column("response_id")]
    public Guid ResponseId { get; set; }

    [Column("selected_by")]
    public Guid SelectedBy { get; set; }

    [Column("selected_at")]
    public DateTime SelectedAt { get; set; }
}

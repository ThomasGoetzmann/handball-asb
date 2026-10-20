using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace HandballAsb.Web.Models;

/// <summary>
/// Table `public.match` (issue #7) — une rencontre à venir de l'Équipe, dont l'existence et les
/// informations proviennent du calendrier FFHB de sa Compétition (ou saisies à la main en v1,
/// issue #22 : pas encore de scraper). StartsAt null = pas encore fixée, donc pas encore un Rdv
/// (CONTEXT.md, cas majoritaire en début de saison, pas l'exception).
/// </summary>
[Table("match")]
public class MatchRow : BaseModel
{
    [PrimaryKey("id", false)]
    public Guid Id { get; set; }

    [Column("team_id")]
    public Guid TeamId { get; set; }

    [Column("competition_id")]
    public Guid CompetitionId { get; set; }

    [Column("starts_at")]
    public DateTime? StartsAt
    {
        get => _startsAt;
        set => _startsAt = value.FixPostgrestTimestamptz();
    }

    private DateTime? _startsAt;

    [Column("opponent")]
    public string? Opponent { get; set; }

    [Column("is_home")]
    public bool? IsHome { get; set; }

    [Column("location")]
    public string? Location { get; set; }

    // GPS FFHB (champ GEO, issue #113) : absent des Matchs manuels, back-fillé au prochain scrape
    // pour un Match déjà connu.
    [Column("location_lat")]
    public double? LocationLat { get; set; }

    [Column("location_lon")]
    public double? LocationLon { get; set; }

    [Column("ext_match_id")]
    public string? ExtMatchId { get; set; }

    // Journée FFHB (issue #158) : numéro et fenêtre date_debut/date_fin de la journée FFHB
    // correspondante, renseignés uniquement pour source=ffhb_scraping (voir CONTEXT.md §Journée) —
    // sert à trier/afficher un Match pas encore daté (MatchService.OrderForDisplay/FilterByHorizon,
    // MatchCard.FormatDate).
    [Column("journee_numero")]
    public int? JourneeNumero { get; set; }

    [Column("estimated_window_start")]
    public DateTime? EstimatedWindowStart { get; set; }

    [Column("estimated_window_end")]
    public DateTime? EstimatedWindowEnd { get; set; }

    // "ffhb_scraping", "ffhb_modified_manually" (Match FFHB modifié, #207) ou "manual" (seed ou Rdv manuel, #27).
    [Column("source")]
    public string Source { get; set; } = string.Empty;

    // Annulation (#27) : jamais supprimé, les Réponses déjà données restent conservées —
    // même règle que TrainingRow.Cancelled.
    [Column("cancelled")]
    public bool Cancelled { get; set; }
}

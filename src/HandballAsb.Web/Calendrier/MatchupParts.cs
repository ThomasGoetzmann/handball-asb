namespace HandballAsb.Web.Calendrier;

/// <summary>
/// Un Match de l'écran Calendrier (issue #190) décomposé en "[Équipe-Compétition]" / "Adversaire"
/// pour un affichage à deux niveaux typographiques (issue #194, voir Calendrier.razor) : l'Équipe du
/// Club en gras, l'Adversaire en accent. <see cref="ClubFirst"/> porte l'ordre Domicile/Extérieur
/// (l'Équipe du Club affichée en premier par défaut si indéterminé), voir
/// <see cref="CalendrierService.BuildMatchupParts"/>.
/// </summary>
public sealed record MatchupParts(string ClubLabel, string Opponent, bool ClubFirst);

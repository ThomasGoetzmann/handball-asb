namespace HandballAsb.Web.Rdv;

/// <summary>
/// Un Présent à un Rdv, avec son identité (issue #118) — nécessaire pour cocher/décocher sa
/// Sélection sur <c>/matchs/{id}/selection</c> et pour scinder le breakdown "Présents" en
/// Sélectionnés / non-sélectionnés sur <see cref="Components.Matches.MatchCard"/>. SelectedAt
/// (null si non sélectionné) ordonne l'affichage de la pastille de rang sur l'écran de Sélection.
/// </summary>
public sealed record PresentPlayer(Guid UserId, Guid ResponseId, string Name, bool Selected, DateTime? SelectedAt);

namespace HandballAsb.Web.Trainings;

/// <summary>
/// Levée par <see cref="TrainingService.RespondAsync"/> quand l'Utilisateur courant n'a pas d'Adhésion Joueur active sur l'Équipe :
/// se marquer Présent/Absent soi-même est réservé au Rôle Joueur
/// (ni Entraîneur ni Admin, voir la migration `response_player_only`).
/// </summary>
public sealed class NotAPlayerException(string teamName) : Exception
{
    public string TeamName { get; } = teamName;
}

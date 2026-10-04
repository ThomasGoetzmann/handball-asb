namespace HandballAsb.Web.Rdv;

/// <summary>
/// Messages affichés à l'Utilisateur quand répondre à un Rdv (ou annuler sa Réponse) échoue,
/// communs aux écrans Match et Entraînement. Pure — testée directement en unitaire.
/// </summary>
public static class RdvResponseMessages
{
    public static string Respond(Exception ex, RdvKind kind, string value) => ex switch
    {
        NotAPlayerException notAPlayer =>
            $"Impossible de se marquer {(value == "present" ? "Présent" : "Absent")}. Ton utilisateur n'est pas configuré " +
            $"en tant que 'Joueur' pour l'équipe {notAPlayer.TeamName}.",
        RdvFinishedException => $"Impossible d'enregistrer la réponse : {FinishedLabel(kind)}.",
        _ => "Impossible d'enregistrer la réponse.",
    };

    public static string CancelResponse(Exception ex, RdvKind kind) => ex switch
    {
        RdvFinishedException => $"Impossible d'annuler la réponse : {FinishedLabel(kind)}.",
        _ => "Impossible d'annuler la réponse.",
    };

    private static string FinishedLabel(RdvKind kind) =>
        kind == RdvKind.Match ? "ce Match est déjà terminé" : "cet Entraînement est déjà terminé";
}

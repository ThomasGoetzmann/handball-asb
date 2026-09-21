namespace HandballAsb.Web.Home;

/// <summary>
/// Décide vers quelle route rediriger "/" une fois l'authentification résolue (issue #192).
/// Pure — testée directement en unitaire, même approche que
/// <see cref="PushNotifications.PushNotificationBannerDismissStore.EvaluateShouldShow"/>.
/// </summary>
public static class HomeRedirectResolver
{
    public static string ResolveTargetPath(bool hasAnyTeam, HomeViewPreference preference)
    {
        // Sans Adhésion (Bénévole pur, issue #191) : Calendrier plutôt qu'Entraînement/Match,
        // qui le bloqueraient sur "Aucune Équipe trouvée" (AppLayout).
        if (!hasAnyTeam)
        {
            return "/calendrier";
        }

        return preference switch
        {
            HomeViewPreference.Matches => "/matchs",
            HomeViewPreference.Calendrier => "/calendrier",
            _ => "/entrainements",
        };
    }
}

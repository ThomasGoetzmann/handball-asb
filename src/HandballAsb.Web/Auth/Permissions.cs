namespace HandballAsb.Web.Auth;

/// <summary>Noms des Permissions (table `permission`), tels que vérifiés par `has_permission`.</summary>
public static class Permissions
{
    public const string GererRdv = "gerer_rdv";
    public const string GererUtilisateurs = "gerer_utilisateurs";
    public const string GererSelectionMatch = "gerer_selection_match";
    public const string RenseignerPresence = "renseigner_presence";
    public const string VoirStatistiques = "voir_statistiques";
    public const string DeclencherScraper = "declencher_scraper";
}

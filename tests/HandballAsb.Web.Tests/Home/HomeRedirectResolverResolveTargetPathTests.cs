using HandballAsb.Web.Home;

namespace HandballAsb.Web.Tests.Home;

/// <summary>
/// Tests unitaires de <c>HomeRedirectResolver.ResolveTargetPath</c> (issue #192) —
/// pure, aucun accès localStorage ni Supabase, donc testable directement.
/// </summary>
public class HomeRedirectResolverResolveTargetPathTests
{
    [Fact]
    public void AvecAdhesionEtPreferenceEntrainementRedirigeVersEntrainements()
    {
        // Arrange : Utilisateur avec au moins une Adhésion, préférence par défaut (Entraînement).

        // Act
        var target = HomeRedirectResolver.ResolveTargetPath(hasAnyTeam: true, HomeViewPreference.Trainings);

        // Assert
        Assert.Equal("/entrainements", target);
    }

    [Fact]
    public void AvecAdhesionEtPreferenceMatchRedirigeVersMatchs()
    {
        // Arrange : Utilisateur avec au moins une Adhésion, préférence Match.

        // Act
        var target = HomeRedirectResolver.ResolveTargetPath(hasAnyTeam: true, HomeViewPreference.Matches);

        // Assert
        Assert.Equal("/matchs", target);
    }

    [Fact]
    public void AvecAdhesionEtPreferenceCalendrierRedirigeVersCalendrier()
    {
        // Arrange : Utilisateur avec au moins une Adhésion, préférence Calendrier (issue #192).

        // Act
        var target = HomeRedirectResolver.ResolveTargetPath(hasAnyTeam: true, HomeViewPreference.Calendrier);

        // Assert
        Assert.Equal("/calendrier", target);
    }

    [Fact]
    public void SansAdhesionRedirigeVersCalendrierMemeAvecPreferenceMatch()
    {
        // Arrange : Utilisateur sans aucune Adhésion (Bénévole pur, issue #191) — Entraînement/Match
        // le bloqueraient sur "Aucune Équipe trouvée", quelle que soit sa préférence mémorisée.

        // Act
        var target = HomeRedirectResolver.ResolveTargetPath(hasAnyTeam: false, HomeViewPreference.Matches);

        // Assert
        Assert.Equal("/calendrier", target);
    }
}

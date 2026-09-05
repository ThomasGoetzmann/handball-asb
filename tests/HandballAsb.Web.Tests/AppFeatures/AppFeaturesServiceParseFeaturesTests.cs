using HandballAsb.Web.AppFeatures;

namespace HandballAsb.Web.Tests.AppFeatures;

/// <summary>
/// Tests unitaires de <c>AppFeaturesService.ParseFeatures</c> (issue #115) — pure, aucun accès
/// réseau, donc testable directement.
/// </summary>
public class AppFeaturesServiceParseFeaturesTests
{
    [Fact]
    public void UneSectionRetourneSonNomEtSesFonctionnalitesDansLOrdre()
    {
        // Arrange
        var content = "# Joueurs\nPremière fonctionnalité\nDeuxième fonctionnalité";

        // Act
        var sections = AppFeaturesService.ParseFeatures(content);

        // Assert
        var section = Assert.Single(sections);
        Assert.Multiple(
            () => Assert.Equal("Joueurs", section.Name),
            () => Assert.Equal(["Première fonctionnalité", "Deuxième fonctionnalité"], section.Features));
    }

    [Fact]
    public void PlusieursSectionsRetourneesDansLOrdreDApparition()
    {
        // Arrange
        var content = "# Joueurs\nFonctionnalité joueur\n# Entraîneurs\nFonctionnalité entraîneur";

        // Act
        var sections = AppFeaturesService.ParseFeatures(content);

        // Assert
        Assert.Equal(["Joueurs", "Entraîneurs"], sections.Select(s => s.Name));
    }

    [Fact]
    public void IgnoreLesLignesVides()
    {
        // Arrange
        var content = "# Joueurs\nFonctionnalité joueur\n\n   \nAutre fonctionnalité joueur\n";

        // Act
        var sections = AppFeaturesService.ParseFeatures(content);

        // Assert
        Assert.Equal(["Fonctionnalité joueur", "Autre fonctionnalité joueur"], Assert.Single(sections).Features);
    }

    [Fact]
    public void ContenuNullRetourneListeVide()
    {
        // Arrange : fichier features.txt absent (ex. non déployé, cf. issue #115).

        // Act
        var sections = AppFeaturesService.ParseFeatures(null);

        // Assert
        Assert.Empty(sections);
    }
}

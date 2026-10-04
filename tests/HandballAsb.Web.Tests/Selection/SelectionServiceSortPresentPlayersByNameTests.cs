using HandballAsb.Web.Matches;
using HandballAsb.Web.Selection;
using HandballAsb.Web.Rdv;

namespace HandballAsb.Web.Tests.Selection;

/// <summary>
/// Tests unitaires de <c>SelectionService.SortPresentPlayersByName</c> — utilisé par l'écran de
/// Sélection (<c>/matchs/{id}/selection</c>) pour afficher les Présents par ordre alphabétique
/// (issue tri alphabétique) plutôt que dans l'ordre retourné par la requête Réponses. Pure, aucun
/// accès Supabase, donc testable directement.
/// </summary>
public class SelectionServiceSortPresentPlayersByNameTests
{
    private static PresentPlayer Player(string name) => new(Guid.NewGuid(), Guid.NewGuid(), name, false, null);

    [Fact]
    public void TrieLesPresentsParOrdreAlphabetique()
    {
        // Arrange
        var players = new List<PresentPlayer> { Player("Zoé"), Player("Alice") };

        // Act
        var sorted = SelectionService.SortPresentPlayersByName(players);

        // Assert
        Assert.Equal(["Alice", "Zoé"], sorted.Select(p => p.Name));
    }
}

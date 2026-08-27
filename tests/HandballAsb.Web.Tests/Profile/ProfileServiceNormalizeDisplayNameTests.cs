using HandballAsb.Web.Profile;

namespace HandballAsb.Web.Tests.Profile;

/// <summary>
/// Tests unitaires de <c>ProfileService.NormalizeDisplayName</c> (validation UI, spec #56 : non vide
/// après trim, longueur max ~50 caractères) — pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class ProfileServiceNormalizeDisplayNameTests
{
    [Fact]
    public void RetireLesEspacesEnDebutEtFin()
    {
        // Arrange

        // Act
        var normalized = ProfileService.NormalizeDisplayName("  Jojo  ");

        // Assert
        Assert.Equal("Jojo", normalized);
    }

    [Fact]
    public void VideApresTrimLeveArgumentException()
    {
        // Arrange

        // Act / Assert
        Assert.Throws<ArgumentException>(() => ProfileService.NormalizeDisplayName("   "));
    }

    [Fact]
    public void PlusDeCinquanteCaracteresLeveArgumentException()
    {
        // Arrange
        var tropLong = new string('a', 51);

        // Act / Assert
        Assert.Throws<ArgumentException>(() => ProfileService.NormalizeDisplayName(tropLong));
    }

    [Fact]
    public void CinquanteCaracteresEstAccepte()
    {
        // Arrange
        var limite = new string('a', 50);

        // Act
        var normalized = ProfileService.NormalizeDisplayName(limite);

        // Assert
        Assert.Equal(limite, normalized);
    }
}

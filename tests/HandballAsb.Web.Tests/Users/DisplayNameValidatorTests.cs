using HandballAsb.Web.Users;

namespace HandballAsb.Web.Tests.Users;

/// <summary>
/// Tests unitaires de <c>DisplayNameValidator.Normalize</c> (validation partagée entre le self-service
/// (spec #56) et la correction d'un tiers par un Admin, issue #98/#112) — pure, aucun accès Supabase,
/// donc testable directement.
/// </summary>
public class DisplayNameValidatorTests
{
    [Fact]
    public void RetireLesEspacesEnDebutEtFin()
    {
        // Arrange

        // Act
        var normalized = DisplayNameValidator.Normalize("  Jojo  ");

        // Assert
        Assert.Equal("Jojo", normalized);
    }

    [Fact]
    public void VideApresTrimLeveArgumentException()
    {
        // Arrange

        // Act / Assert
        Assert.Throws<ArgumentException>(() => DisplayNameValidator.Normalize("   "));
    }

    [Fact]
    public void PlusDeCinquanteCaracteresLeveArgumentException()
    {
        // Arrange
        var tropLong = new string('a', 51);

        // Act / Assert
        Assert.Throws<ArgumentException>(() => DisplayNameValidator.Normalize(tropLong));
    }

    [Fact]
    public void CinquanteCaracteresEstAccepte()
    {
        // Arrange
        var limite = new string('a', 50);

        // Act
        var normalized = DisplayNameValidator.Normalize(limite);

        // Assert
        Assert.Equal(limite, normalized);
    }
}

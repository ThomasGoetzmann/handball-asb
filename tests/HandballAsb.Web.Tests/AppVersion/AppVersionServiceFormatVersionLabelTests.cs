using HandballAsb.Web.AppVersion;

namespace HandballAsb.Web.Tests.AppVersion;

/// <summary>
/// Tests unitaires de <c>AppVersionService.FormatVersionLabel</c> (issue #106) — pure, aucun
/// accès réseau, donc testable directement.
/// </summary>
public class AppVersionServiceFormatVersionLabelTests
{
    [Fact]
    public void AvecCommitRetourneLeLibelleCommit()
    {
        // Arrange

        // Act
        var label = AppVersionService.FormatVersionLabel("a1b2c3d", deployedAt: null);

        // Assert
        Assert.Equal("commit : a1b2c3d", label);
    }

    [Fact]
    public void AvecCommitEtDateRetourneLeLibelleCommitSuiviDeLaDate()
    {
        // Arrange

        // Act
        var label = AppVersionService.FormatVersionLabel("a1b2c3d", "12/09/2026 22:32");

        // Assert
        Assert.Equal("commit : a1b2c3d — 12/09/2026 22:32", label);
    }

    [Fact]
    public void SansCommitRetourneDev()
    {
        // Arrange : fichier build-info.json absent (ex. exécution locale, hors CI, cf. issue #106).

        // Act
        var label = AppVersionService.FormatVersionLabel(null, deployedAt: null);

        // Assert
        Assert.Equal("commit : dev", label);
    }

    [Fact]
    public void SansCommitIgnoreLaDateEtRetourneDev()
    {
        // Arrange : cas qui ne devrait pas se produire en pratique (date sans commit), mais le
        // fallback "dev" doit rester prioritaire.

        // Act
        var label = AppVersionService.FormatVersionLabel(null, "12/09/2026 22:32");

        // Assert
        Assert.Equal("commit : dev", label);
    }
}

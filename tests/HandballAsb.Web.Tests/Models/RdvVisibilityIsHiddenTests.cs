using HandballAsb.Web.Models;

namespace HandballAsb.Web.Tests.Models;

/// <summary>
/// Tests unitaires de <c>RdvVisibility.IsHidden</c> (préférence « Cacher les rdv passés »,
/// Préférences ⚙, issue #137) — pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class RdvVisibilityIsHiddenTests
{
    private static readonly DateTime Today = new(2026, 1, 15);

    [Fact]
    public void NextDay_GardeLeRdvDuJourMeme()
    {
        // Act
        var isHidden = RdvVisibility.IsHidden(Today, Today, PastRdvVisibilityPreference.NextDay);

        // Assert
        Assert.False(isHidden);
    }

    [Fact]
    public void NextDay_CacheLeRdvDeLaVeille()
    {
        // Arrange
        var veille = Today.AddDays(-1);

        // Act
        var isHidden = RdvVisibility.IsHidden(veille, Today, PastRdvVisibilityPreference.NextDay);

        // Assert
        Assert.True(isHidden);
    }

    [Fact]
    public void OneDayLater_GardeEncoreLeRdvDeLaVeille()
    {
        // Arrange
        var veille = Today.AddDays(-1);

        // Act
        var isHidden = RdvVisibility.IsHidden(veille, Today, PastRdvVisibilityPreference.OneDayLater);

        // Assert
        Assert.False(isHidden);
    }

    [Fact]
    public void OneDayLater_CacheLeRdvDAvantHier()
    {
        // Arrange
        var avantHier = Today.AddDays(-2);

        // Act
        var isHidden = RdvVisibility.IsHidden(avantHier, Today, PastRdvVisibilityPreference.OneDayLater);

        // Assert
        Assert.True(isHidden);
    }

    [Fact]
    public void OneWeekLater_GardeLeRdvDESixJours()
    {
        // Arrange
        var ilYASixJours = Today.AddDays(-6);

        // Act
        var isHidden = RdvVisibility.IsHidden(ilYASixJours, Today, PastRdvVisibilityPreference.OneWeekLater);

        // Assert
        Assert.False(isHidden);
    }

    [Fact]
    public void OneWeekLater_CacheLeRdvDESeptJours()
    {
        // Arrange
        var ilYASeptJours = Today.AddDays(-7);

        // Act
        var isHidden = RdvVisibility.IsHidden(ilYASeptJours, Today, PastRdvVisibilityPreference.OneWeekLater);

        // Assert
        Assert.True(isHidden);
    }

    [Fact]
    public void OneMonthLater_GardeLeRdvDE29Jours()
    {
        // Arrange
        var ilYA29Jours = Today.AddDays(-29);

        // Act
        var isHidden = RdvVisibility.IsHidden(ilYA29Jours, Today, PastRdvVisibilityPreference.OneMonthLater);

        // Assert
        Assert.False(isHidden);
    }

    [Fact]
    public void OneMonthLater_CacheLeRdvDE30Jours()
    {
        // Arrange
        var ilYA30Jours = Today.AddDays(-30);

        // Act
        var isHidden = RdvVisibility.IsHidden(ilYA30Jours, Today, PastRdvVisibilityPreference.OneMonthLater);

        // Assert
        Assert.True(isHidden);
    }

    [Fact]
    public void Never_NeCacheJamaisUnRdvTresAncien()
    {
        // Arrange
        var ilYAUnAn = Today.AddYears(-1);

        // Act
        var isHidden = RdvVisibility.IsHidden(ilYAUnAn, Today, PastRdvVisibilityPreference.Never);

        // Assert
        Assert.False(isHidden);
    }

    [Fact]
    public void IgnoreLHeureEtNeGardeQueLaDateCalendaire()
    {
        // Arrange : Rdv hier à 23h, "maintenant" aujourd'hui à 0h01 — un seul jour calendaire
        // d'écart malgré moins d'une heure d'écart réelle.
        var rdvHierSoir = Today.AddDays(-1).AddHours(23);
        var maintenantTresTot = Today.AddMinutes(1);

        // Act
        var isHidden = RdvVisibility.IsHidden(rdvHierSoir, maintenantTresTot, PastRdvVisibilityPreference.NextDay);

        // Assert
        Assert.True(isHidden);
    }
}

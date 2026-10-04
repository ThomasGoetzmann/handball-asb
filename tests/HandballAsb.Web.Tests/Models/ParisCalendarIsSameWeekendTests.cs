using HandballAsb.Web.Models;

namespace HandballAsb.Web.Tests.Models;

/// <summary>
/// Tests unitaires de <c>ParisCalendar.IsSameWeekend</c> (CONTEXT.md § Double sélection) — pure,
/// aucun accès Supabase, donc testable directement.
/// </summary>
public class ParisCalendarIsSameWeekendTests
{
    [Fact]
    public void SamediEtDimancheDuMemeWeekendSontLeMemeWeekend()
    {
        // Arrange
        var samedi = new DateTime(2026, 9, 12);
        var dimanche = new DateTime(2026, 9, 13);

        // Act
        var same = ParisCalendar.IsSameWeekend(samedi, dimanche);

        // Assert
        Assert.True(same);
    }

    [Fact]
    public void DeuxSamedisDeWeekendsDifferentsNeSontPasLeMemeWeekend()
    {
        // Arrange
        var samedi12 = new DateTime(2026, 9, 12);
        var samediSuivant = new DateTime(2026, 9, 19);

        // Act
        var same = ParisCalendar.IsSameWeekend(samedi12, samediSuivant);

        // Assert
        Assert.False(same);
    }

    [Fact]
    public void VendrediEtDimancheDuMemeWeekendSontLeMemeWeekend()
    {
        // Arrange
        var vendredi = new DateTime(2026, 9, 11);
        var dimanche = new DateTime(2026, 9, 13);

        // Act
        var same = ParisCalendar.IsSameWeekend(vendredi, dimanche);

        // Assert
        Assert.True(same);
    }

    [Fact]
    public void UnMatchEnSemaineNestJamaisLeMemeWeekendQuUnSamediProche()
    {
        // Arrange — issue #170 : strictement vendredi-dimanche, un Match en semaine (lundi-jeudi)
        // n'est jamais concerné, même le lundi qui suit immédiatement le weekend.
        var lundi = new DateTime(2026, 9, 14);
        var samediPrecedent = new DateTime(2026, 9, 12);

        // Act
        var same = ParisCalendar.IsSameWeekend(lundi, samediPrecedent);

        // Assert
        Assert.False(same);
    }
}

using HandballAsb.Web.Models;

namespace HandballAsb.Web.Tests.Models;

/// <summary>
/// Tests unitaires de <see cref="ParisCalendar"/> — conversion UTC/Paris, format français des dates
/// et weekend. Pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class ParisCalendarTests
{
    [Fact]
    public void FromUtc_EnEte_AjouteDeuxHeures()
    {
        // Arrange
        var utc = new DateTime(2026, 9, 12, 18, 0, 0, DateTimeKind.Utc);

        // Act
        var paris = ParisCalendar.FromUtc(utc);

        // Assert
        Assert.Equal(new DateTime(2026, 9, 12, 20, 0, 0), paris);
    }

    [Fact]
    public void FromUtc_EnHiver_AjouteUneHeure()
    {
        // Arrange
        var utc = new DateTime(2027, 1, 16, 18, 0, 0, DateTimeKind.Utc);

        // Act
        var paris = ParisCalendar.FromUtc(utc);

        // Assert
        Assert.Equal(new DateTime(2027, 1, 16, 19, 0, 0), paris);
    }

    [Fact]
    public void ToUtc_EstLInverseDeFromUtc()
    {
        // Arrange
        var utc = new DateTime(2026, 9, 12, 18, 0, 0, DateTimeKind.Utc);

        // Act
        var roundTrip = ParisCalendar.ToUtc(ParisCalendar.FromUtc(utc));

        // Assert
        Assert.Equal(utc, roundTrip);
    }

    [Fact]
    public void DateOf_UnMatchDeFinDeSoireUtcTombeLeLendemainAParis()
    {
        // Arrange — 22h30 UTC en été = 00h30 le lendemain à Paris.
        var utc = new DateTime(2026, 9, 12, 22, 30, 0, DateTimeKind.Utc);

        // Act
        var date = ParisCalendar.DateOf(utc);

        // Assert
        Assert.Equal(new DateTime(2026, 9, 13), date);
    }

    [Fact]
    public void FormatDay_MetEnMajusculeLeJourEtLeMois()
    {
        // Arrange
        var samedi = new DateTime(2026, 9, 26, 20, 0, 0);

        // Act
        var label = ParisCalendar.FormatDay(samedi);

        // Assert
        Assert.Equal("Samedi 26 Septembre", label);
    }

    [Fact]
    public void FormatShortDay_AbregeLeJour()
    {
        // Arrange
        var samedi = new DateTime(2026, 9, 12);

        // Act
        var label = ParisCalendar.FormatShortDay(samedi);

        // Assert
        Assert.Equal("sam. 12", label);
    }

    [Fact]
    public void FormatTime_AfficheHeuresEtMinutesAvecUnH()
    {
        // Arrange
        var heure = new DateTime(2026, 9, 12, 9, 5, 0);

        // Act
        var label = ParisCalendar.FormatTime(heure);

        // Assert
        Assert.Equal("09h05", label);
    }

    [Fact]
    public void FormatWindow_UnSeulMoisNeRepetePasLeMois()
    {
        // Arrange
        var start = new DateTime(2026, 9, 18);
        var end = new DateTime(2026, 9, 20);

        // Act
        var label = ParisCalendar.FormatWindow(start, end);

        // Assert
        Assert.Equal("18-20 sept.", label);
    }

    [Fact]
    public void FormatWindow_SurDeuxMoisAfficheLesDeuxMois()
    {
        // Arrange
        var start = new DateTime(2026, 9, 30);
        var end = new DateTime(2026, 10, 2);

        // Act
        var label = ParisCalendar.FormatWindow(start, end);

        // Assert
        Assert.Equal("30 sept.-2 oct.", label);
    }

    [Theory]
    [InlineData(2026, 9, 11)] // vendredi
    [InlineData(2026, 9, 12)] // samedi
    [InlineData(2026, 9, 13)] // dimanche
    public void WeekendOf_VendrediSamediDimanche_RenvoieLeDimancheDuWeekend(int year, int month, int day)
    {
        // Arrange
        var jour = new DateTime(year, month, day);

        // Act
        var weekend = ParisCalendar.WeekendOf(jour);

        // Assert
        Assert.Equal(new DateTime(2026, 9, 13), weekend);
    }

    [Theory]
    [InlineData(2026, 9, 7)]  // lundi
    [InlineData(2026, 9, 8)]  // mardi
    [InlineData(2026, 9, 9)]  // mercredi
    [InlineData(2026, 9, 10)] // jeudi
    public void WeekendOf_EnSemaine_RenvoieNull(int year, int month, int day)
    {
        // Arrange
        var jour = new DateTime(year, month, day);

        // Act
        var weekend = ParisCalendar.WeekendOf(jour);

        // Assert
        Assert.Null(weekend);
    }

    [Fact]
    public void IsSameWeekend_UnDimancheSoirUtcPasseMinuitAParisSortDuWeekend()
    {
        // Arrange — dimanche 22h30 UTC = lundi 00h30 à Paris.
        var samedi = new DateTime(2026, 9, 12, 12, 0, 0, DateTimeKind.Utc);
        var dimancheSoirUtc = new DateTime(2026, 9, 13, 22, 30, 0, DateTimeKind.Utc);

        // Act
        var same = ParisCalendar.IsSameWeekend(samedi, dimancheSoirUtc);

        // Assert
        Assert.False(same);
    }
}

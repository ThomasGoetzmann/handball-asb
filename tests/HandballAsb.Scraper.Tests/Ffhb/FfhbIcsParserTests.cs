using HandballAsb.Scraper.Ffhb;

namespace HandballAsb.Scraper.Tests.Ffhb;

public class FfhbIcsParserTests
{
    // Extrait réel (research/scraping-ffhb.md §2.3), un seul VEVENT.
    private const string SampleIcs = """
        BEGIN:VCALENDAR
        VERSION:2.0
        PRODID:spatie/icalendar-generator
        NAME:Matchs de BETSCHDORF dans 67-02 2E DIVISION TERRITORIALE MASCULINS
        BEGIN:VEVENT
        UID:2879477
        DTSTAMP:20260823T152503Z
        DTSTART;TZID=Europe/Paris:20260912T200000
        DTEND;TZID=Europe/Paris:20260912T213000
        SUMMARY:VOSGES DU NORD SM1 vs BETSCHDORF SM1
        DESCRIPTION:67-02 2E DIVISION TERRITORIALE MASCULINS - Journée 1
        URL:https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-02-2e-division-territoriale-masculins-32548/poule-191123/rencontre-2659019/
        LOCATION:GYMNASE DE MONTROUGE\, 8 rues des soeurs 67110\, NIEDERBRONN LES BAINS
        GEO:48.95668;7.63605
        END:VEVENT
        END:VCALENDAR
        """;

    [Fact]
    public void Parse_reads_ext_rencontre_id_from_match_sheet_url()
    {
        // Arrange — SampleIcs (champ de classe)

        // Act
        var events = FfhbIcsParser.Parse(SampleIcs);

        // Assert
        Assert.Equal("2659019", Assert.Single(events).ExtRencontreId);
    }

    [Fact]
    public void Parse_converts_local_paris_start_to_utc()
    {
        // Arrange — SampleIcs (champ de classe), 12/09/2026 20h00 Europe/Paris = heure d'été (+02:00).

        // Act
        var events = FfhbIcsParser.Parse(SampleIcs);

        // Assert
        Assert.Equal(new DateTimeOffset(2026, 9, 12, 18, 0, 0, TimeSpan.Zero), Assert.Single(events).StartUtc);
    }

    [Fact]
    public void Parse_unescapes_commas_in_location()
    {
        // Arrange — SampleIcs (champ de classe)

        // Act
        var events = FfhbIcsParser.Parse(SampleIcs);

        // Assert
        Assert.Equal("GYMNASE DE MONTROUGE, 8 rues des soeurs 67110, NIEDERBRONN LES BAINS", Assert.Single(events).Location);
    }

    [Fact]
    public void Parse_reads_latitude_and_longitude_from_geo()
    {
        // Arrange — SampleIcs (champ de classe)

        // Act
        var events = FfhbIcsParser.Parse(SampleIcs);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(48.95668, Assert.Single(events).Lat),
            () => Assert.Equal(7.63605, Assert.Single(events).Lon));
    }

    [Fact]
    public void Parse_leaves_lat_and_lon_null_when_geo_is_absent()
    {
        // Arrange
        const string icsWithoutGeo = """
            BEGIN:VCALENDAR
            VERSION:2.0
            BEGIN:VEVENT
            UID:2879477
            DTSTART;TZID=Europe/Paris:20260912T200000
            SUMMARY:VOSGES DU NORD SM1 vs BETSCHDORF SM1
            URL:https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-02-2e-division-territoriale-masculins-32548/poule-191123/rencontre-2659019/
            END:VEVENT
            END:VCALENDAR
            """;

        // Act
        var events = FfhbIcsParser.Parse(icsWithoutGeo);

        // Assert
        Assert.Multiple(
            () => Assert.Null(Assert.Single(events).Lat),
            () => Assert.Null(Assert.Single(events).Lon));
    }

    [Fact]
    public void Parse_ignores_events_without_a_usable_match_sheet_url()
    {
        // Arrange
        const string icsWithoutUrl = """
            BEGIN:VCALENDAR
            VERSION:2.0
            BEGIN:VEVENT
            UID:2879477
            DTSTART;TZID=Europe/Paris:20260912T200000
            SUMMARY:VOSGES DU NORD SM1 vs BETSCHDORF SM1
            END:VEVENT
            END:VCALENDAR
            """;

        // Act
        var events = FfhbIcsParser.Parse(icsWithoutUrl);

        // Assert
        Assert.Empty(events);
    }
}

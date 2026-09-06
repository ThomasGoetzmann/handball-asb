using HandballAsb.Scraper.Ffhb;
using HandballAsb.Scraper.Matching;

namespace HandballAsb.Scraper.Tests.Matching;

public class MatchMapperTests
{
    private const string ClubName = "BETSCHDORF";
    private static readonly Dictionary<string, FfhbIcsEvent> NoIcsEvents = new();
    private static readonly List<FfhbJournee> NoJournees = [];

    [Fact]
    public void Map_sets_is_home_false_and_opponent_from_equipe1_when_club_is_equipe2()
    {
        // Arrange
        var rencontres = new[]
        {
            new FfhbRencontre("2659019", Date: null, Equipe1Libelle: "VOSGES DU NORD SM1", Equipe2Libelle: "BETSCHDORF SM1", JourneeNumero: 1),
        };

        // Act
        var matches = MatchMapper.Map(ClubName, rencontres, NoIcsEvents, NoJournees);

        // Assert
        Assert.Multiple(
            () => Assert.False(matches.Single().IsHome),
            () => Assert.Equal("VOSGES DU NORD SM1", matches.Single().Opponent));
    }

    [Fact]
    public void Map_sets_is_home_true_and_opponent_from_equipe2_when_club_is_equipe1()
    {
        // Arrange
        var rencontres = new[]
        {
            new FfhbRencontre("2659024", Date: null, Equipe1Libelle: "BETSCHDORF SM1", Equipe2Libelle: "HBC RHENAN SM2", JourneeNumero: 1),
        };

        // Act
        var matches = MatchMapper.Map(ClubName, rencontres, NoIcsEvents, NoJournees);

        // Assert
        Assert.Multiple(
            () => Assert.True(matches.Single().IsHome),
            () => Assert.Equal("HBC RHENAN SM2", matches.Single().Opponent));
    }

    [Fact]
    public void Map_skips_rencontres_not_involving_the_club()
    {
        // Arrange
        var rencontres = new[]
        {
            new FfhbRencontre("2659099", Date: null, Equipe1Libelle: "HAGUENAU SM3", Equipe2Libelle: "HBC RHENAN SM2", JourneeNumero: 1),
        };

        // Act
        var matches = MatchMapper.Map(ClubName, rencontres, NoIcsEvents, NoJournees);

        // Assert
        Assert.Empty(matches);
    }

    [Fact]
    public void Map_falls_back_to_html_date_when_no_ics_event_matches()
    {
        // Arrange — Match pas encore dans le flux iCal (research : matchs non datés absents du flux).
        var date = new DateTimeOffset(2026, 9, 27, 16, 0, 0, TimeSpan.FromHours(2));
        var rencontres = new[]
        {
            new FfhbRencontre("2659029", date, "HAGUENAU SM3", "BETSCHDORF SM1", JourneeNumero: 1),
        };

        // Act
        var matches = MatchMapper.Map(ClubName, rencontres, NoIcsEvents, NoJournees);

        // Assert
        Assert.Equal(date, Assert.Single(matches).StartsAt);
    }

    [Fact]
    public void Map_prefers_ics_start_and_location_when_a_matching_event_exists()
    {
        // Arrange — iCal source principale (spec §6.1) : la date HTML est ignorée au profit de la
        // date/salle iCal quand les deux sont disponibles pour le même ext_rencontreId.
        var htmlDate = new DateTimeOffset(2026, 9, 12, 20, 0, 0, TimeSpan.FromHours(2));
        var icsStart = new DateTimeOffset(2026, 9, 12, 18, 0, 0, TimeSpan.Zero);
        var rencontres = new[]
        {
            new FfhbRencontre("2659019", htmlDate, "VOSGES DU NORD SM1", "BETSCHDORF SM1", JourneeNumero: 1),
        };
        var icsEventsByExtRencontreId = new Dictionary<string, FfhbIcsEvent>
        {
            ["2659019"] = new FfhbIcsEvent("2659019", icsStart, "GYMNASE DE MONTROUGE"),
        };

        // Act
        var matches = MatchMapper.Map(ClubName, rencontres, icsEventsByExtRencontreId, NoJournees);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(icsStart, matches.Single().StartsAt),
            () => Assert.Equal("GYMNASE DE MONTROUGE", matches.Single().Location));
    }

    [Fact]
    public void Map_propagates_lat_and_lon_from_the_matching_ics_event()
    {
        // Arrange
        var rencontres = new[]
        {
            new FfhbRencontre("2659019", Date: null, "VOSGES DU NORD SM1", "BETSCHDORF SM1", JourneeNumero: 1),
        };
        var icsEventsByExtRencontreId = new Dictionary<string, FfhbIcsEvent>
        {
            ["2659019"] = new FfhbIcsEvent(
                "2659019", DateTimeOffset.UtcNow, "GYMNASE DE MONTROUGE", Lat: 48.95668, Lon: 7.63605),
        };

        // Act
        var matches = MatchMapper.Map(ClubName, rencontres, icsEventsByExtRencontreId, NoJournees);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(48.95668, matches.Single().Lat),
            () => Assert.Equal(7.63605, matches.Single().Lon));
    }

    [Fact]
    public void Map_returns_null_starts_at_for_a_not_yet_dated_match()
    {
        // Arrange — cas majoritaire en début de saison (CONTEXT.md) : pas encore un Rdv.
        var rencontres = new[]
        {
            new FfhbRencontre("2659034", Date: null, Equipe1Libelle: "BETSCHDORF SM1", Equipe2Libelle: "STRASBOURG SUD SM2", JourneeNumero: 1),
        };

        // Act
        var matches = MatchMapper.Map(ClubName, rencontres, NoIcsEvents, NoJournees);

        // Assert
        Assert.Null(Assert.Single(matches).StartsAt);
    }

    [Fact]
    public void Map_propagates_journee_numero_and_estimated_window_from_the_matching_journee()
    {
        // Arrange — issue #158 : Journée sert à positionner/afficher un Match pas encore daté.
        var rencontres = new[]
        {
            new FfhbRencontre("2659019", Date: null, "VOSGES DU NORD SM1", "BETSCHDORF SM1", JourneeNumero: 5),
        };
        var journees = new[]
        {
            new FfhbJournee(5, new DateTime(2026, 9, 18), new DateTime(2026, 9, 20)),
        };

        // Act
        var matches = MatchMapper.Map(ClubName, rencontres, NoIcsEvents, journees);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(5, matches.Single().JourneeNumero),
            () => Assert.Equal(new DateTime(2026, 9, 18), matches.Single().EstimatedWindowStart),
            () => Assert.Equal(new DateTime(2026, 9, 20), matches.Single().EstimatedWindowEnd));
    }

    [Fact]
    public void Map_leaves_estimated_window_null_when_no_journee_matches_the_rencontres_numero()
    {
        // Arrange — cas défensif (pas une rupture de schéma) : la journée n'est pas trouvée.
        var rencontres = new[]
        {
            new FfhbRencontre("2659019", Date: null, "VOSGES DU NORD SM1", "BETSCHDORF SM1", JourneeNumero: 5),
        };

        // Act
        var matches = MatchMapper.Map(ClubName, rencontres, NoIcsEvents, NoJournees);

        // Assert
        Assert.Multiple(
            () => Assert.Null(matches.Single().EstimatedWindowStart),
            () => Assert.Null(matches.Single().EstimatedWindowEnd));
    }
}

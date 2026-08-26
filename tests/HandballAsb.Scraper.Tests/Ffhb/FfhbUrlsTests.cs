using HandballAsb.Scraper.Ffhb;

namespace HandballAsb.Scraper.Tests.Ffhb;

public class FfhbUrlsTests
{
    [Fact]
    public void ExtractCompetitionId_returns_trailing_slug_number()
    {
        // Arrange
        const string url = "https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-02-2e-division-territoriale-masculins-32548/";

        // Act
        var extCompetitionId = FfhbUrls.ExtractCompetitionId(url);

        // Assert
        Assert.Equal("32548", extCompetitionId);
    }

    [Fact]
    public void ExtractCompetitionId_throws_when_url_has_no_trailing_number()
    {
        // Arrange
        const string url = "https://www.ffhandball.fr/competitions/pas-de-numero/";

        // Act
        var act = () => FfhbUrls.ExtractCompetitionId(url);

        // Assert
        Assert.Throws<FfhbScrapingException>(act);
    }

    [Fact]
    public void BuildIcsUrl_combines_competition_and_structure_ids()
    {
        // Arrange
        const string extCompetitionId = "32548";
        const string extStructureId = "1393";

        // Act
        var url = FfhbUrls.BuildIcsUrl(extCompetitionId, extStructureId);

        // Assert
        Assert.Equal("https://competition-calendar.ffhandball.fr/c-32548/s-1393.ics", url);
    }

    [Fact]
    public void BuildJourneeUrl_appends_poule_and_journee_segments()
    {
        // Arrange
        const string competitionUrl = "https://www.ffhandball.fr/competitions/.../67-02-2e-division-territoriale-masculins-32548/";

        // Act
        var url = FfhbUrls.BuildJourneeUrl(competitionUrl, "191123", 5);

        // Assert
        Assert.Equal(
            "https://www.ffhandball.fr/competitions/.../67-02-2e-division-territoriale-masculins-32548/poule-191123/journee-5/",
            url);
    }

    [Fact]
    public void ExtractRencontreId_reads_trailing_number_from_match_sheet_url()
    {
        // Arrange
        const string url = "https://www.ffhandball.fr/competitions/.../poule-191123/rencontre-2659019/";

        // Act
        var extRencontreId = FfhbUrls.ExtractRencontreId(url);

        // Assert
        Assert.Equal("2659019", extRencontreId);
    }

    [Fact]
    public void ExtractRencontreId_returns_null_when_url_is_null()
    {
        // Arrange
        const string? url = null;

        // Act
        var extRencontreId = FfhbUrls.ExtractRencontreId(url);

        // Assert
        Assert.Null(extRencontreId);
    }
}

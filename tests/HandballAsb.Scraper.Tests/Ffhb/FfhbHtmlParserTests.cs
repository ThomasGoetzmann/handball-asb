using HandballAsb.Scraper.Ffhb;

namespace HandballAsb.Scraper.Tests.Ffhb;

public class FfhbHtmlParserTests
{
    [Fact]
    public void ExtractComponentAttributes_decodes_html_entities_from_named_component()
    {
        // Arrange
        const string html = """
            <div>
              <smartfire-component name='competitions---mini-classement-or-ads' attributes="{&quot;ignored&quot;:true}"></smartfire-component>
              <smartfire-component name='competitions---rencontre-list' attributes="{&quot;poule&quot;:{&quot;ext_pouleId&quot;:&quot;191123&quot;}}"></smartfire-component>
            </div>
            """;

        // Act
        var json = FfhbHtmlParser.ExtractComponentAttributes(html, "competitions---rencontre-list");

        // Assert
        Assert.Equal("""{"poule":{"ext_pouleId":"191123"}}""", json);
    }

    [Fact]
    public void ExtractComponentAttributes_returns_null_when_component_absent()
    {
        // Arrange
        const string html = "<div>rien à voir ici</div>";

        // Act
        var json = FfhbHtmlParser.ExtractComponentAttributes(html, "competitions---rencontre-list");

        // Assert
        Assert.Null(json);
    }

    [Fact]
    public void ParseRencontreList_reads_poule_id_journee_count_and_rencontres()
    {
        // Arrange — extrait réel (anonymisé) research/scraping-ffhb.md §1.2 + addendum 2026-09-06.
        const string json = """
            {
              "poule": {
                "ext_pouleId": "191123",
                "journees": "[{\"journee_numero\":1,\"date_debut\":\"2026-09-11\",\"date_fin\":\"2026-09-13\"},{\"journee_numero\":2,\"date_debut\":\"2026-09-18\",\"date_fin\":\"2026-09-20\"}]"
              },
              "rencontres": [
                {
                  "ext_rencontreId": "2659019",
                  "date": "2026-09-12T20:00:00+02:00",
                  "equipe1Libelle": "VOSGES DU NORD SM1",
                  "equipe2Libelle": "BETSCHDORF SM1",
                  "journeeNumero": "1"
                },
                {
                  "ext_rencontreId": "2659024",
                  "date": null,
                  "equipe1Libelle": "BETSCHDORF SM1",
                  "equipe2Libelle": "HBC RHENAN SM2",
                  "journeeNumero": "2"
                }
              ]
            }
            """;

        // Act
        var payload = FfhbHtmlParser.ParseRencontreList(json);

        // Assert
        Assert.Multiple(
            () => Assert.Equal("191123", payload.ExtPouleId),
            () => Assert.Equal(2, payload.JourneeCount),
            () => Assert.Equal(2, payload.Rencontres.Count),
            () => Assert.Equal(
                new DateTimeOffset(2026, 9, 12, 20, 0, 0, TimeSpan.FromHours(2)),
                payload.Rencontres[0].Date),
            () => Assert.Null(payload.Rencontres[1].Date),
            () => Assert.Equal(1, payload.Rencontres[0].JourneeNumero),
            () => Assert.Equal(2, payload.Rencontres[1].JourneeNumero),
            () => Assert.Equal(
                new FfhbJournee(1, new DateTime(2026, 9, 11), new DateTime(2026, 9, 13)),
                payload.Journees[0]),
            () => Assert.Equal(
                new FfhbJournee(2, new DateTime(2026, 9, 18), new DateTime(2026, 9, 20)),
                payload.Journees[1]));
    }

    [Fact]
    public void ParseRencontreList_tolerates_journee_with_no_match_for_the_club()
    {
        // Arrange — journée d'exemption (research §3.1 : SM1 J9/J20, poule à nombre impair d'équipes).
        const string json = """
            {
              "poule": {
                "ext_pouleId": "191123",
                "journees": "[{\"journee_numero\":1,\"date_debut\":\"2026-09-11\",\"date_fin\":\"2026-09-13\"}]"
              }
            }
            """;

        // Act
        var payload = FfhbHtmlParser.ParseRencontreList(json);

        // Assert
        Assert.Empty(payload.Rencontres);
    }

    [Fact]
    public void ParseRencontreList_throws_when_poule_id_is_missing()
    {
        // Arrange
        const string json = """{ "poule": { "journees": "[]" } }""";

        // Act
        var act = () => FfhbHtmlParser.ParseRencontreList(json);

        // Assert
        Assert.Throws<FfhbScrapingException>(act);
    }

    [Fact]
    public void ParseRencontreList_throws_on_a_date_without_an_explicit_offset()
    {
        // Arrange — research §1.4 : la fiche de match sert une variante naïve (UTC implicite),
        // piège documenté qu'on refuse plutôt que de deviner un fuseau.
        const string json = """
            {
              "poule": { "ext_pouleId": "191123", "journees": "[{}]" },
              "rencontres": [
                { "ext_rencontreId": "1", "date": "2026-09-12 18:00:00", "equipe1Libelle": "A", "equipe2Libelle": "B" }
              ]
            }
            """;

        // Act
        var act = () => FfhbHtmlParser.ParseRencontreList(json);

        // Assert
        Assert.Throws<FfhbScrapingException>(act);
    }

    [Fact]
    public void ParseRencontreList_throws_when_a_rencontre_is_missing_a_team_label()
    {
        // Arrange
        const string json = """
            {
              "poule": { "ext_pouleId": "191123", "journees": "[{}]" },
              "rencontres": [ { "ext_rencontreId": "1", "date": null, "equipe1Libelle": "A" } ]
            }
            """;

        // Act
        var act = () => FfhbHtmlParser.ParseRencontreList(json);

        // Assert
        Assert.Throws<FfhbScrapingException>(act);
    }

    [Fact]
    public void ExtractComponentAttributes_and_ParsePouleSelector_read_the_two_poules_of_a_real_competition_page()
    {
        // Arrange — extrait réel (anonymisé, tronqué à 2 des 9 poules) de la page -11 masculins
        // (issue #157) : `competitions---poule-selector` liste toutes les poules de la Compétition,
        // chacune avec sa propre fenêtre de journées, contrairement à `competitions---rencontre-list`
        // qui ne porte que la poule sélectionnée.
        const string html = """
            <div>
              <smartfire-component name='competitions---poule-selector' attributes="{&quot;poules&quot;:[{&quot;id&quot;:&quot;239662&quot;,&quot;ext_pouleId&quot;:&quot;191672&quot;,&quot;libelle&quot;:&quot;67-11M D1 PLE A HAUTE&quot;,&quot;journees&quot;:&quot;[{\&quot;journee_numero\&quot;:1,\&quot;date_debut\&quot;:\&quot;2026-09-25\&quot;,\&quot;date_fin\&quot;:\&quot;2026-09-27\&quot;}]&quot;},{&quot;id&quot;:&quot;239664&quot;,&quot;ext_pouleId&quot;:&quot;191675&quot;,&quot;libelle&quot;:&quot;67-11M D1 PLE B HAUTE&quot;,&quot;journees&quot;:&quot;[{\&quot;journee_numero\&quot;:1,\&quot;date_debut\&quot;:\&quot;2026-09-25\&quot;,\&quot;date_fin\&quot;:\&quot;2026-09-27\&quot;}]&quot;}]}"></smartfire-component>
            </div>
            """;

        // Act
        var json = FfhbHtmlParser.ExtractComponentAttributes(html, "competitions---poule-selector")!;
        var poules = FfhbHtmlParser.ParsePouleSelector(json);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(2, poules.Count),
            () => Assert.Equal(["191672", "191675"], poules.Select(p => p.ExtPouleId)),
            () => Assert.All(poules, p => Assert.Equal(1, p.JourneeCount)),
            () => Assert.All(poules, p => Assert.Equal(
                new FfhbJournee(1, new DateTime(2026, 9, 25), new DateTime(2026, 9, 27)),
                Assert.Single(p.Journees))));
    }

    [Fact]
    public void ParsePouleSelector_throws_when_poules_property_is_missing()
    {
        // Arrange
        const string json = """{ "selected_poule": { "ext_pouleId": "191672" } }""";

        // Act
        var act = () => FfhbHtmlParser.ParsePouleSelector(json);

        // Assert
        Assert.Throws<FfhbScrapingException>(act);
    }
}

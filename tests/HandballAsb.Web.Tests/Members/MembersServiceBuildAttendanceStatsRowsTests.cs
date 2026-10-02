using HandballAsb.Web.Members;
using HandballAsb.Web.Models;

namespace HandballAsb.Web.Tests.Members;

/// <summary>
/// Tests unitaires de <c>MembersService.BuildAttendanceStatsRows</c> (issue #121, résolution #95) —
/// pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class MembersServiceBuildAttendanceStatsRowsTests
{
    private static readonly DateTime Now = new(2026, 9, 5, 18, 0, 0, DateTimeKind.Utc);
    private static readonly Guid PlayerRoleId = Guid.NewGuid();
    private static readonly Guid CoachRoleId = Guid.NewGuid();
    private static readonly RoleRow[] Roles =
    [
        new() { Id = PlayerRoleId, Name = "player", ScopeType = "equipe" },
        new() { Id = CoachRoleId, Name = "coach", ScopeType = "equipe" },
    ];

    private static UserRow User(string displayName) => new() { Id = Guid.NewGuid(), DisplayName = displayName };

    private static MembershipRow Membership(Guid userId, Guid teamId, Guid roleId, DateTime? endDate = null) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        TeamId = teamId,
        RoleId = roleId,
        EndDate = endDate,
    };

    private static TrainingRow Training(Guid teamId, DateTime startsAt, bool cancelled = false) => new()
    {
        Id = Guid.NewGuid(),
        TeamId = teamId,
        StartsAt = startsAt,
        Cancelled = cancelled,
    };

    private static ResponseRow Response(Guid trainingId, Guid userId, string value) => new()
    {
        Id = Guid.NewGuid(),
        TrainingId = trainingId,
        UserId = userId,
        Value = value,
    };

    private static MatchRow Match(Guid teamId, DateTime? startsAt, bool cancelled = false, Guid? competitionId = null) => new()
    {
        Id = Guid.NewGuid(),
        TeamId = teamId,
        CompetitionId = competitionId ?? Guid.NewGuid(),
        StartsAt = startsAt,
        Cancelled = cancelled,
    };

    private static CompetitionRow Competition(Guid teamId, string label) => new()
    {
        Id = Guid.NewGuid(),
        TeamId = teamId,
        Label = label,
    };

    private static ResponseRow MatchResponse(Guid matchId, Guid userId, string value) => new()
    {
        Id = Guid.NewGuid(),
        MatchId = matchId,
        UserId = userId,
        Value = value,
    };

    private static MatchSelectionRow Selection(Guid responseId) => new()
    {
        Id = Guid.NewGuid(),
        ResponseId = responseId,
        SelectedBy = Guid.NewGuid(),
    };

    [Fact]
    public void JoueurPresentATousLesEntrainementsPassesDeLaSaison_A100PourCent()
    {
        // Arrange : un Joueur, une Équipe, un seul Entraînement passé de la Saison en cours (2026-2027).
        var teamId = Guid.NewGuid();
        var joueur = User("Jojo");
        var training = Training(teamId, new DateTime(2026, 8, 15, 0, 0, 0, DateTimeKind.Utc));

        // Act
        var rows = MembersService.BuildAttendanceStatsRows(
            [joueur],
            [Membership(joueur.Id, teamId, PlayerRoleId)], Roles,
            teamId,
            [training],
            [],
            [Response(training.Id, joueur.Id, "present")],
            [],
            Now);

        // Assert
        var row = Assert.Single(rows);
        Assert.Equal((1, 1), (row.PresentTrainingCount, row.TotalTrainingCount));
    }

    [Fact]
    public void EntrainementSansReponse_CompteAuDenominateurSansCompterAuNumerateur()
    {
        // Arrange : « Sans réponse » = absence de ligne response (CONTEXT.md), compte quand même au total.
        var teamId = Guid.NewGuid();
        var joueur = User("Jojo");
        var training = Training(teamId, new DateTime(2026, 8, 15, 0, 0, 0, DateTimeKind.Utc));

        // Act
        var rows = MembersService.BuildAttendanceStatsRows(
            [joueur], [Membership(joueur.Id, teamId, PlayerRoleId)], Roles, teamId, [training], [], [], [], Now);

        // Assert
        var row = Assert.Single(rows);
        Assert.Equal((0, 1), (row.PresentTrainingCount, row.TotalTrainingCount));
    }

    [Fact]
    public void EntrainementAnnule_EstExcluDuDenominateur()
    {
        // Arrange : Entraînement annulé (cancelled=true, reflète training_cancellation) — jamais sollicité de Réponse.
        var teamId = Guid.NewGuid();
        var joueur = User("Jojo");
        var annule = Training(teamId, new DateTime(2026, 8, 15, 0, 0, 0, DateTimeKind.Utc), cancelled: true);

        // Act
        var rows = MembersService.BuildAttendanceStatsRows(
            [joueur], [Membership(joueur.Id, teamId, PlayerRoleId)], Roles, teamId, [annule], [], [], [], Now);

        // Assert
        var row = Assert.Single(rows);
        Assert.Equal(0, row.TotalTrainingCount);
    }

    [Fact]
    public void EntrainementDUneSaisonPrecedente_EstExcluDuDenominateur()
    {
        // Arrange : Entraînement du 15 août 2025 → Saison 2025-2026, révolue par rapport à Now (2026-2027).
        var teamId = Guid.NewGuid();
        var joueur = User("Jojo");
        var trainingSaisonPrecedente = Training(teamId, new DateTime(2025, 8, 15, 0, 0, 0, DateTimeKind.Utc));

        // Act
        var rows = MembersService.BuildAttendanceStatsRows(
            [joueur], [Membership(joueur.Id, teamId, PlayerRoleId)], Roles, teamId,
            [trainingSaisonPrecedente], [], [], [], Now);

        // Assert
        var row = Assert.Single(rows);
        Assert.Equal(0, row.TotalTrainingCount);
    }

    [Fact]
    public void EntrainementPasEncorePasse_EstExcluDuDenominateur()
    {
        // Arrange : Entraînement à venir (après Now) — pas encore un Entraînement "passé".
        var teamId = Guid.NewGuid();
        var joueur = User("Jojo");
        var trainingAVenir = Training(teamId, Now.AddDays(1));

        // Act
        var rows = MembersService.BuildAttendanceStatsRows(
            [joueur], [Membership(joueur.Id, teamId, PlayerRoleId)], Roles, teamId, [trainingAVenir], [], [], [], Now);

        // Assert
        var row = Assert.Single(rows);
        Assert.Equal(0, row.TotalTrainingCount);
    }

    [Fact]
    public void EntrainementDUneAutreEquipe_EstExclu()
    {
        // Arrange : le dénominateur est scopé à l'Équipe (Taux de présence, CONTEXT.md).
        var teamId = Guid.NewGuid();
        var autreEquipeId = Guid.NewGuid();
        var joueur = User("Jojo");
        var trainingAutreEquipe = Training(autreEquipeId, new DateTime(2026, 8, 15, 0, 0, 0, DateTimeKind.Utc));

        // Act
        var rows = MembersService.BuildAttendanceStatsRows(
            [joueur], [Membership(joueur.Id, teamId, PlayerRoleId)], Roles, teamId,
            [trainingAutreEquipe], [], [], [], Now);

        // Assert
        var row = Assert.Single(rows);
        Assert.Equal(0, row.TotalTrainingCount);
    }

    [Fact]
    public void AdhesionJoueurRetiree_NApparaitPasDansLesLignes()
    {
        // Arrange : Adhésion Joueur retirée en cours de Saison (end_date renseignée) — sort du tableau (résolution #95).
        var teamId = Guid.NewGuid();
        var ancienJoueur = User("Jojo");

        // Act
        var rows = MembersService.BuildAttendanceStatsRows(
            [ancienJoueur],
            [Membership(ancienJoueur.Id, teamId, PlayerRoleId, DateTime.UtcNow.AddDays(-1))], Roles,
            teamId, [], [], [], [], Now);

        // Assert
        Assert.Empty(rows);
    }

    [Fact]
    public void EntraineurSansAdhesionJoueur_NApparaitPasDansLesLignes()
    {
        // Arrange : Entraîneur pur (Adhésion coach uniquement) — hors périmètre (résolution #95 : Adhésion Joueur active).
        var teamId = Guid.NewGuid();
        var entraineur = User("Coach");

        // Act
        var rows = MembersService.BuildAttendanceStatsRows(
            [entraineur], [Membership(entraineur.Id, teamId, CoachRoleId)], Roles, teamId, [], [], [], [], Now);

        // Assert
        Assert.Empty(rows);
    }

    [Fact]
    public void Selections_SontVentileesParCompetition_AvecLeNombreDeMatchsConnus()
    {
        // Arrange : SM1 a 2 Matchs dont 1 sélectionné, SM2 a 1 Match sélectionné.
        var teamId = Guid.NewGuid();
        var joueur = User("Jojo");
        var sm1 = Competition(teamId, "SM1");
        var sm2 = Competition(teamId, "SM2");
        var sm1Match1 = Match(teamId, new DateTime(2026, 8, 1, 0, 0, 0, DateTimeKind.Utc), competitionId: sm1.Id);
        var sm1Match2 = Match(teamId, new DateTime(2026, 8, 8, 0, 0, 0, DateTimeKind.Utc), competitionId: sm1.Id);
        var sm2Match = Match(teamId, new DateTime(2026, 8, 9, 0, 0, 0, DateTimeKind.Utc), competitionId: sm2.Id);
        var response1 = MatchResponse(sm1Match1.Id, joueur.Id, "present");
        var response2 = MatchResponse(sm2Match.Id, joueur.Id, "present");

        // Act
        var rows = MembersService.BuildAttendanceStatsRows(
            [joueur], [Membership(joueur.Id, teamId, PlayerRoleId)], Roles, teamId, [], [sm1Match1, sm1Match2, sm2Match],
            [response1, response2], [Selection(response1.Id), Selection(response2.Id)], Now,
            competitions: [sm2, sm1]);

        // Assert : colonnes dans l'ordre alphabétique du libellé, quel que soit l'ordre d'entrée.
        var row = Assert.Single(rows);
        Assert.Equal(
            [("SM1", 1, 2), ("SM2", 1, 1)],
            row.SelectionsByCompetition.Select(c => (c.Label, c.SelectionCount, c.KnownMatchCount)));
    }

    [Fact]
    public void Colonnes_ChampionnatsDeLEquipeDAbord_PuisLesAutresCompetitions()
    {
        // Arrange : la Coupe « CdM Enc. » passerait avant SM1/SM2 en ordre alphabétique pur.
        var teamId = Guid.NewGuid();
        var joueur = User("Jojo");
        var coupe = Competition(teamId, "CdM Enc.");
        var sm1 = Competition(teamId, "SM1");
        var sm2 = Competition(teamId, "SM2");
        var matches = new[] { coupe, sm1, sm2 }
            .Select(c => Match(teamId, new DateTime(2026, 8, 1, 0, 0, 0, DateTimeKind.Utc), competitionId: c.Id))
            .ToList();

        // Act
        var rows = MembersService.BuildAttendanceStatsRows(
            [joueur], [Membership(joueur.Id, teamId, PlayerRoleId)], Roles, teamId, [], matches,
            [], [], Now, competitions: [coupe, sm2, sm1], teamName: "SM");

        // Assert
        var row = Assert.Single(rows);
        Assert.Equal(["SM1", "SM2", "CdM Enc."], row.SelectionsByCompetition.Select(c => c.Label));
    }

    [Fact]
    public void MatchSansDate_CompteDansLesMatchsConnusDeLaCompetition()
    {
        // Arrange : un Match daté, un Match à confirmer (starts_at null).
        var teamId = Guid.NewGuid();
        var joueur = User("Jojo");
        var sm1 = Competition(teamId, "SM1");
        var matchDate = Match(teamId, new DateTime(2026, 8, 1, 0, 0, 0, DateTimeKind.Utc), competitionId: sm1.Id);
        var aConfirmer = Match(teamId, null, competitionId: sm1.Id);

        // Act
        var rows = MembersService.BuildAttendanceStatsRows(
            [joueur], [Membership(joueur.Id, teamId, PlayerRoleId)], Roles, teamId, [], [matchDate, aConfirmer],
            [], [], Now, competitions: [sm1]);

        // Assert
        var row = Assert.Single(rows);
        Assert.Equal(2, Assert.Single(row.SelectionsByCompetition).KnownMatchCount);
    }

    [Fact]
    public void MatchAnnule_EstExcluDesMatchsConnusEtDesSelections()
    {
        // Arrange : un Match annulé sur lequel le Joueur était sélectionné, un Match normal.
        var teamId = Guid.NewGuid();
        var joueur = User("Jojo");
        var sm1 = Competition(teamId, "SM1");
        var annule = Match(teamId, new DateTime(2026, 8, 1, 0, 0, 0, DateTimeKind.Utc), cancelled: true, competitionId: sm1.Id);
        var normal = Match(teamId, new DateTime(2026, 8, 8, 0, 0, 0, DateTimeKind.Utc), competitionId: sm1.Id);
        var response = MatchResponse(annule.Id, joueur.Id, "present");

        // Act
        var rows = MembersService.BuildAttendanceStatsRows(
            [joueur], [Membership(joueur.Id, teamId, PlayerRoleId)], Roles, teamId, [], [annule, normal],
            [response], [Selection(response.Id)], Now, competitions: [sm1]);

        // Assert
        var row = Assert.Single(rows);
        var stat = Assert.Single(row.SelectionsByCompetition);
        Assert.Equal((0, 1), (stat.SelectionCount, stat.KnownMatchCount));
    }

    [Fact]
    public void CompetitionSansMatchConnu_NAPasDeColonne()
    {
        // Arrange : SM2 n'a aucun Match en base (ex. Coupe pas encore tirée au sort).
        var teamId = Guid.NewGuid();
        var joueur = User("Jojo");
        var sm1 = Competition(teamId, "SM1");
        var sm2 = Competition(teamId, "SM2");
        var match = Match(teamId, new DateTime(2026, 8, 1, 0, 0, 0, DateTimeKind.Utc), competitionId: sm1.Id);

        // Act
        var rows = MembersService.BuildAttendanceStatsRows(
            [joueur], [Membership(joueur.Id, teamId, PlayerRoleId)], Roles, teamId, [], [match],
            [], [], Now, competitions: [sm1, sm2]);

        // Assert
        var row = Assert.Single(rows);
        Assert.Equal(["SM1"], row.SelectionsByCompetition.Select(c => c.Label));
    }

    [Fact]
    public void MatchDUneSaisonPrecedente_EstExcluDesMatchsConnusEtDesSelections()
    {
        // Arrange : Match du 1er août 2025 → Saison 2025-2026, révolue par rapport à Now (2026-2027).
        var teamId = Guid.NewGuid();
        var joueur = User("Jojo");
        var sm1 = Competition(teamId, "SM1");
        var matchSaisonPrecedente = Match(teamId, new DateTime(2025, 8, 1, 0, 0, 0, DateTimeKind.Utc), competitionId: sm1.Id);
        var response = MatchResponse(matchSaisonPrecedente.Id, joueur.Id, "present");

        // Act
        var rows = MembersService.BuildAttendanceStatsRows(
            [joueur], [Membership(joueur.Id, teamId, PlayerRoleId)], Roles, teamId, [], [matchSaisonPrecedente],
            [response], [Selection(response.Id)], Now, competitions: [sm1]);

        // Assert : plus aucun Match connu cette Saison → pas de colonne.
        var row = Assert.Single(rows);
        Assert.Empty(row.SelectionsByCompetition);
    }

    [Fact]
    public void ReponseAbsentSurUnRdvPasse_CompteCommeAyantRepondu()
    {
        // Arrange : Fiabilité compte toute Réponse (Présent OU Absent), contrairement à
        // PresentTrainingCount qui ne compte que "present".
        var teamId = Guid.NewGuid();
        var joueur = User("Jojo");
        var training = Training(teamId, new DateTime(2026, 8, 15, 0, 0, 0, DateTimeKind.Utc));

        // Act
        var rows = MembersService.BuildAttendanceStatsRows(
            [joueur], [Membership(joueur.Id, teamId, PlayerRoleId)], Roles, teamId,
            [training], [], [Response(training.Id, joueur.Id, "absent")], [], Now);

        // Assert
        var row = Assert.Single(rows);
        Assert.Equal((1, 1), (row.RespondedRdvCount, row.TotalRdvCount));
    }

    [Fact]
    public void SansReponseSurUnRdvPasse_CompteAuDenominateurFiabiliteSansCompterAuNumerateur()
    {
        // Arrange
        var teamId = Guid.NewGuid();
        var joueur = User("Jojo");
        var training = Training(teamId, new DateTime(2026, 8, 15, 0, 0, 0, DateTimeKind.Utc));

        // Act
        var rows = MembersService.BuildAttendanceStatsRows(
            [joueur], [Membership(joueur.Id, teamId, PlayerRoleId)], Roles, teamId, [training], [], [], [], Now);

        // Assert
        var row = Assert.Single(rows);
        Assert.Equal((0, 1), (row.RespondedRdvCount, row.TotalRdvCount));
    }

    [Fact]
    public void FiabiliteCombineEntrainementsEtMatchsPassesDeLaSaison()
    {
        // Arrange : un Entraînement et un Match passés, tous deux comptent au dénominateur Fiabilité.
        var teamId = Guid.NewGuid();
        var joueur = User("Jojo");
        var training = Training(teamId, new DateTime(2026, 8, 1, 0, 0, 0, DateTimeKind.Utc));
        var match = Match(teamId, new DateTime(2026, 8, 8, 0, 0, 0, DateTimeKind.Utc));

        // Act
        var rows = MembersService.BuildAttendanceStatsRows(
            [joueur], [Membership(joueur.Id, teamId, PlayerRoleId)], Roles, teamId, [training], [match],
            [Response(training.Id, joueur.Id, "present"), MatchResponse(match.Id, joueur.Id, "absent")], [], Now);

        // Assert
        var row = Assert.Single(rows);
        Assert.Equal((2, 2), (row.RespondedRdvCount, row.TotalRdvCount));
    }

    [Fact]
    public void MatchAnnule_EstExcluDuDenominateurFiabilite()
    {
        // Arrange : Match annulé — jamais sollicité de Réponse (même règle que l'Entraînement annulé, CONTEXT.md).
        var teamId = Guid.NewGuid();
        var joueur = User("Jojo");
        var matchAnnule = Match(teamId, new DateTime(2026, 8, 8, 0, 0, 0, DateTimeKind.Utc), cancelled: true);

        // Act
        var rows = MembersService.BuildAttendanceStatsRows(
            [joueur], [Membership(joueur.Id, teamId, PlayerRoleId)], Roles, teamId, [], [matchAnnule], [], [], Now);

        // Assert
        var row = Assert.Single(rows);
        Assert.Equal(0, row.TotalRdvCount);
    }

    [Fact]
    public void MatchPasEncorePasse_EstExcluDuDenominateurFiabilite()
    {
        // Arrange : Match à venir — contrairement aux Sélections, la Fiabilité ne porte que sur les Rdv passés.
        var teamId = Guid.NewGuid();
        var joueur = User("Jojo");
        var matchAVenir = Match(teamId, Now.AddDays(1));

        // Act
        var rows = MembersService.BuildAttendanceStatsRows(
            [joueur], [Membership(joueur.Id, teamId, PlayerRoleId)], Roles, teamId, [], [matchAVenir], [], [], Now);

        // Assert
        var row = Assert.Single(rows);
        Assert.Equal(0, row.TotalRdvCount);
    }

    [Fact]
    public void EntrainementAvantLeMoisDeDepart_EstExcluDuDenominateur()
    {
        // Arrange : Entraînement du 20 août, mois de départ = septembre.
        var teamId = Guid.NewGuid();
        var joueur = User("Jojo");
        var avantMoisDeDepart = Training(teamId, new DateTime(2026, 8, 20, 18, 0, 0, DateTimeKind.Utc));
        var apresMoisDeDepart = Training(teamId, new DateTime(2026, 9, 3, 18, 0, 0, DateTimeKind.Utc));

        // Act
        var rows = MembersService.BuildAttendanceStatsRows(
            [joueur], [Membership(joueur.Id, teamId, PlayerRoleId)], Roles, teamId,
            [avantMoisDeDepart, apresMoisDeDepart], [], [], [], Now,
            startMonth: new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc));

        // Assert
        var row = Assert.Single(rows);
        Assert.Equal(1, row.TotalTrainingCount);
    }

    [Fact]
    public void MoisDeDepartDUneSaisonPrecedente_EstIgnoreEtLaSaisonEnCoursCommenceAuPremierJuillet()
    {
        // Arrange : mois de départ = mars 2026 (Saison 2025-2026) alors que Now est dans la Saison 2026-2027.
        var teamId = Guid.NewGuid();
        var joueur = User("Jojo");
        var saisonPrecedente = Training(teamId, new DateTime(2026, 3, 10, 18, 0, 0, DateTimeKind.Utc));
        var saisonEnCours = Training(teamId, new DateTime(2026, 8, 15, 18, 0, 0, DateTimeKind.Utc));

        // Act
        var rows = MembersService.BuildAttendanceStatsRows(
            [joueur], [Membership(joueur.Id, teamId, PlayerRoleId)], Roles, teamId,
            [saisonPrecedente, saisonEnCours], [], [], [], Now,
            startMonth: new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc));

        // Assert
        var row = Assert.Single(rows);
        Assert.Equal(1, row.TotalTrainingCount);
    }

    [Fact]
    public void RdvAvantLeMoisDeDepart_EstExcluDeLaFiabilite()
    {
        // Arrange : un Entraînement et un Match avant septembre, un Match après.
        var teamId = Guid.NewGuid();
        var joueur = User("Jojo");
        var trainingAvant = Training(teamId, new DateTime(2026, 8, 20, 18, 0, 0, DateTimeKind.Utc));
        var matchAvant = Match(teamId, new DateTime(2026, 8, 25, 15, 0, 0, DateTimeKind.Utc));
        var matchApres = Match(teamId, new DateTime(2026, 9, 4, 15, 0, 0, DateTimeKind.Utc));

        // Act
        var rows = MembersService.BuildAttendanceStatsRows(
            [joueur], [Membership(joueur.Id, teamId, PlayerRoleId)], Roles, teamId,
            [trainingAvant], [matchAvant, matchApres],
            [Response(trainingAvant.Id, joueur.Id, "present"), MatchResponse(matchApres.Id, joueur.Id, "absent")],
            [], Now,
            startMonth: new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc));

        // Assert
        var row = Assert.Single(rows);
        Assert.Equal((1, 1), (row.RespondedRdvCount, row.TotalRdvCount));
    }

    [Fact]
    public void MoisDeDepart_NeFiltrePasLesSelectionsParCompetition()
    {
        // Arrange : deux Matchs sélectionnés, l'un avant septembre, l'autre après — le filtre
        // Mois de départ ne concerne que Présence et Fiabilité, jamais les Sélections.
        var teamId = Guid.NewGuid();
        var joueur = User("Jojo");
        var sm1 = Competition(teamId, "SM1");
        var matchAvant = Match(teamId, new DateTime(2026, 8, 25, 15, 0, 0, DateTimeKind.Utc), competitionId: sm1.Id);
        var matchApres = Match(teamId, new DateTime(2026, 9, 4, 15, 0, 0, DateTimeKind.Utc), competitionId: sm1.Id);
        var reponseAvant = MatchResponse(matchAvant.Id, joueur.Id, "present");
        var reponseApres = MatchResponse(matchApres.Id, joueur.Id, "present");

        // Act
        var rows = MembersService.BuildAttendanceStatsRows(
            [joueur], [Membership(joueur.Id, teamId, PlayerRoleId)], Roles, teamId,
            [], [matchAvant, matchApres], [reponseAvant, reponseApres],
            [Selection(reponseAvant.Id), Selection(reponseApres.Id)], Now,
            startMonth: new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc), competitions: [sm1]);

        // Assert
        var row = Assert.Single(rows);
        var stat = Assert.Single(row.SelectionsByCompetition);
        Assert.Equal((2, 2), (stat.SelectionCount, stat.KnownMatchCount));
    }

    [Fact]
    public void EntrainementExactementAuDebutDuMoisDeDepart_EstInclus()
    {
        // Arrange : Entraînement le 1er septembre à 00:00 UTC pile.
        var teamId = Guid.NewGuid();
        var joueur = User("Jojo");
        var pile = Training(teamId, new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc));

        // Act
        var rows = MembersService.BuildAttendanceStatsRows(
            [joueur], [Membership(joueur.Id, teamId, PlayerRoleId)], Roles, teamId,
            [pile], [], [], [], Now,
            startMonth: new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc));

        // Assert
        var row = Assert.Single(rows);
        Assert.Equal(1, row.TotalTrainingCount);
    }
}

using HandballAsb.Web.Matches;
using HandballAsb.Web.Selection;
using HandballAsb.Web.Models;

namespace HandballAsb.Web.Tests.Selection;

/// <summary>
/// Tests unitaires de <c>SelectionService.FindDoubleSelectionConflicts</c> (CONTEXT.md § Double
/// sélection, issue #170) — pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class SelectionServiceFindDoubleSelectionConflictsTests
{
    private static readonly Guid TeamId = Guid.NewGuid();

    private static MatchRow Match(Guid id, Guid competitionId, DateTime? startsAt, bool cancelled = false) => new()
    {
        Id = id,
        TeamId = TeamId,
        CompetitionId = competitionId,
        StartsAt = startsAt,
        Opponent = "Adversaire",
        Source = "manual",
        Cancelled = cancelled,
    };

    [Fact]
    public void AucuneAutreCompetitionNeDonneAucunConflit()
    {
        // Arrange
        var dimanche13 = Match(Guid.NewGuid(), Guid.NewGuid(), new DateTime(2026, 9, 13));

        // Act
        var conflicts = SelectionService.FindDoubleSelectionConflicts(
            dimanche13, otherMatchesSameTeam: [], competitionLabelById: new Dictionary<Guid, string>(),
            selectedUserIdsByMatchId: new Dictionary<Guid, IReadOnlyList<Guid>>());

        // Assert
        Assert.Empty(conflicts);
    }

    [Fact]
    public void JoueurSelectionneSurUneAutreCompetitionLeMemeWeekendEstUnConflit()
    {
        // Arrange — issue #170 : SM1 samedi 12, SM2 dimanche 13, même Équipe, même weekend.
        var joueur = Guid.NewGuid();
        var sm1Id = Guid.NewGuid();
        var sm2Id = Guid.NewGuid();
        var sm1Samedi12 = Match(Guid.NewGuid(), sm1Id, new DateTime(2026, 9, 12));
        var sm2Dimanche13 = Match(Guid.NewGuid(), sm2Id, new DateTime(2026, 9, 13));
        var competitionLabelById = new Dictionary<Guid, string> { [sm1Id] = "SM1", [sm2Id] = "SM2" };
        var selectedUserIdsByMatchId = new Dictionary<Guid, IReadOnlyList<Guid>>
        {
            [sm1Samedi12.Id] = [joueur],
        };

        // Act
        var conflicts = SelectionService.FindDoubleSelectionConflicts(
            sm2Dimanche13, otherMatchesSameTeam: [sm1Samedi12], competitionLabelById, selectedUserIdsByMatchId);

        // Assert
        Assert.Equal([new SelectionService.DoubleSelectionConflict("SM1", sm1Samedi12.StartsAt!.Value)], conflicts[joueur]);
    }

    [Fact]
    public void UneSelectionSurLaMemeCompetitionNestJamaisUnConflit()
    {
        // Arrange — Q1 : la Double sélection ne compare qu'entre Compétitions différentes.
        var joueur = Guid.NewGuid();
        var sm1Id = Guid.NewGuid();
        var sm1Samedi12 = Match(Guid.NewGuid(), sm1Id, new DateTime(2026, 9, 12));
        var sm1DimancheAutreMatch = Match(Guid.NewGuid(), sm1Id, new DateTime(2026, 9, 13));
        var selectedUserIdsByMatchId = new Dictionary<Guid, IReadOnlyList<Guid>> { [sm1Samedi12.Id] = [joueur] };

        // Act
        var conflicts = SelectionService.FindDoubleSelectionConflicts(
            sm1DimancheAutreMatch, [sm1Samedi12], new Dictionary<Guid, string>(), selectedUserIdsByMatchId);

        // Assert
        Assert.Empty(conflicts);
    }

    [Fact]
    public void UneSelectionSurUnMatchPasEncoreDateNestJamaisUnConflit()
    {
        // Arrange — Q5 : un Match non daté est exclu de la détection.
        var joueur = Guid.NewGuid();
        var sm2Dimanche13 = Match(Guid.NewGuid(), Guid.NewGuid(), new DateTime(2026, 9, 13));
        var sm1PasEncoreDate = Match(Guid.NewGuid(), Guid.NewGuid(), startsAt: null);
        var selectedUserIdsByMatchId = new Dictionary<Guid, IReadOnlyList<Guid>> { [sm1PasEncoreDate.Id] = [joueur] };

        // Act
        var conflicts = SelectionService.FindDoubleSelectionConflicts(
            sm2Dimanche13, [sm1PasEncoreDate], new Dictionary<Guid, string>(), selectedUserIdsByMatchId);

        // Assert
        Assert.Empty(conflicts);
    }

    [Fact]
    public void UneSelectionSurUnMatchDejaTermineCompteQuandMeme()
    {
        // Arrange — Q7 : la Sélection passée reste un fait pertinent, même Match Terminé.
        var joueur = Guid.NewGuid();
        var sm1Id = Guid.NewGuid();
        var sm1SamediDejaJoue = Match(Guid.NewGuid(), sm1Id, new DateTime(2020, 1, 4)); // samedi, très passé
        var sm2DimancheAVenir = Match(Guid.NewGuid(), Guid.NewGuid(), new DateTime(2020, 1, 5));
        var competitionLabelById = new Dictionary<Guid, string> { [sm1Id] = "SM1" };
        var selectedUserIdsByMatchId = new Dictionary<Guid, IReadOnlyList<Guid>> { [sm1SamediDejaJoue.Id] = [joueur] };

        // Act
        var conflicts = SelectionService.FindDoubleSelectionConflicts(
            sm2DimancheAVenir, [sm1SamediDejaJoue], competitionLabelById, selectedUserIdsByMatchId);

        // Assert
        Assert.Equal([new SelectionService.DoubleSelectionConflict("SM1", sm1SamediDejaJoue.StartsAt!.Value)], conflicts[joueur]);
    }

    [Fact]
    public void UneSelectionSurUnMatchAnnuleNestJamaisUnConflit()
    {
        // Arrange — un Match annulé garde ses Réponses/Sélections (jamais supprimées), mais n'a
        // plus lieu : le compter donnerait une fausse alerte de disponibilité.
        var joueur = Guid.NewGuid();
        var sm2Dimanche13 = Match(Guid.NewGuid(), Guid.NewGuid(), new DateTime(2026, 9, 13));
        var sm1SamediAnnule = Match(Guid.NewGuid(), Guid.NewGuid(), new DateTime(2026, 9, 12), cancelled: true);
        var selectedUserIdsByMatchId = new Dictionary<Guid, IReadOnlyList<Guid>> { [sm1SamediAnnule.Id] = [joueur] };

        // Act
        var conflicts = SelectionService.FindDoubleSelectionConflicts(
            sm2Dimanche13, [sm1SamediAnnule], new Dictionary<Guid, string>(), selectedUserIdsByMatchId);

        // Assert
        Assert.Empty(conflicts);
    }

    [Fact]
    public void DeuxAutresCompetitionsLeMemeWeekendDonnentDeuxLignesDeConflit()
    {
        // Arrange — Q9 : lister tous les conflits, pas seulement le premier trouvé.
        var joueur = Guid.NewGuid();
        var sm1Id = Guid.NewGuid();
        var coupeId = Guid.NewGuid();
        var sm1Samedi12 = Match(Guid.NewGuid(), sm1Id, new DateTime(2026, 9, 12));
        var coupeSamedi12 = Match(Guid.NewGuid(), coupeId, new DateTime(2026, 9, 12));
        var sm2Dimanche13 = Match(Guid.NewGuid(), Guid.NewGuid(), new DateTime(2026, 9, 13));
        var competitionLabelById = new Dictionary<Guid, string> { [sm1Id] = "SM1", [coupeId] = "Coupe" };
        var selectedUserIdsByMatchId = new Dictionary<Guid, IReadOnlyList<Guid>>
        {
            [sm1Samedi12.Id] = [joueur],
            [coupeSamedi12.Id] = [joueur],
        };

        // Act
        var conflicts = SelectionService.FindDoubleSelectionConflicts(
            sm2Dimanche13, [sm1Samedi12, coupeSamedi12], competitionLabelById, selectedUserIdsByMatchId);

        // Assert
        Assert.Equal(
            [
                new SelectionService.DoubleSelectionConflict("SM1", sm1Samedi12.StartsAt!.Value),
                new SelectionService.DoubleSelectionConflict("Coupe", coupeSamedi12.StartsAt!.Value),
            ],
            conflicts[joueur]);
    }
}

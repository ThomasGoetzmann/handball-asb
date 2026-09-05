using HandballAsb.Web.Models;
using HandballAsb.Web.Trainings;

namespace HandballAsb.Web.Tests.Trainings;

/// <summary>
/// Tests unitaires de <c>TrainingService.ResolveCancellationReason</c> (issue #114) —
/// pure, aucun accès Supabase, donc testable directement.
/// </summary>
public class TrainingServiceResolveCancellationReasonTests
{
    // Mardi 3 novembre 2026.
    private static readonly DateTime AMardi = new(2026, 11, 3);

    [Fact]
    public void RenvoieLeMotifQuandIlDiffereDuDefaut()
    {
        // Arrange
        var cancellation = new TrainingCancellationRow
        {
            StartDate = AMardi,
            EndDate = AMardi,
            Reason = "Vacances",
            CreatedAt = new DateTime(2026, 10, 1),
        };

        // Act
        var reason = TrainingService.ResolveCancellationReason([cancellation], AMardi);

        // Assert
        Assert.Equal("Vacances", reason);
    }

    [Fact]
    public void RenvoieNullQuandLeMotifEstLeDefaut()
    {
        // Arrange : "quick cancel" par carte, motif toujours vide donc valeur par défaut
        // (TrainingService.CreateCancellationAsync) — jamais de suffixe sur le badge.
        var cancellation = new TrainingCancellationRow
        {
            StartDate = AMardi,
            EndDate = AMardi,
            Reason = "Entraînement annulé",
            CreatedAt = new DateTime(2026, 10, 1),
        };

        // Act
        var reason = TrainingService.ResolveCancellationReason([cancellation], AMardi);

        // Assert
        Assert.Null(reason);
    }

    [Fact]
    public void RenvoieNullSansAnnulationCorrespondante()
    {
        // Arrange : une plage d'Annulation qui ne couvre pas la date de l'occurrence.
        var cancellation = new TrainingCancellationRow
        {
            StartDate = AMardi.AddDays(-7),
            EndDate = AMardi.AddDays(-7),
            Reason = "Vacances",
            CreatedAt = new DateTime(2026, 10, 1),
        };

        // Act
        var reason = TrainingService.ResolveCancellationReason([cancellation], AMardi);

        // Assert
        Assert.Null(reason);
    }

    [Fact]
    public void PrendLeMotifDeLAnnulationLaPlusRecenteEnCasDeChevauchement()
    {
        // Arrange : rétablir puis ré-annuler sur une période différente sans jamais supprimer
        // l'ancienne ligne (spec issue #94) — deux plages couvrent la même date.
        var ancienne = new TrainingCancellationRow
        {
            StartDate = AMardi,
            EndDate = AMardi,
            Reason = "Vacances",
            CreatedAt = new DateTime(2026, 10, 1),
        };
        var recente = new TrainingCancellationRow
        {
            StartDate = AMardi,
            EndDate = AMardi,
            Reason = "Match contre Soultz",
            CreatedAt = new DateTime(2026, 10, 15),
        };

        // Act
        var reason = TrainingService.ResolveCancellationReason([ancienne, recente], AMardi);

        // Assert
        Assert.Equal("Match contre Soultz", reason);
    }
}

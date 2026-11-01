using HandballAsb.Web.Members;
using HandballAsb.Web.Models;

namespace HandballAsb.Web.Tests.Members;

/// <summary>
/// Tests unitaires de <c>MembersService.BuildSeasonAnonymizationSummaries</c> (issue #117) — pure,
/// aucun accès Supabase, donc testable directement.
/// </summary>
public class MembersServiceBuildSeasonAnonymizationSummariesTests
{
    private static readonly DateTime Now = new(2026, 9, 5, 0, 0, 0, DateTimeKind.Utc);

    private static TrainingRow Training(Guid id, DateTime startsAt) => new() { Id = id, StartsAt = startsAt };

    private static ResponseRow Response(Guid trainingId, Guid? userId) =>
        new() { Id = Guid.NewGuid(), TrainingId = trainingId, UserId = userId, Value = "present" };

    [Fact]
    public void ReponseIdentifieeDUneSaisonPasseeEcoulee_EstCompteeEnAttente()
    {
        // Arrange : Entraînement du 15 août 2024 → Saison 2024-2025, entièrement écoulée (on est en 2026).
        var trainingId = Guid.NewGuid();
        var trainings = new[] { Training(trainingId, new DateTime(2024, 8, 15, 0, 0, 0, DateTimeKind.Utc)) };
        var responses = new[] { Response(trainingId, Guid.NewGuid()) };

        // Act
        var summaries = MembersService.BuildSeasonAnonymizationSummaries(
            trainings, [], responses, [], [], Now);

        // Assert
        var summary = Assert.Single(summaries);
        Assert.Equal(1, summary.PendingResponseCount);
    }

    [Fact]
    public void ReponseDeLaSaisonEnCours_NApparaitPas()
    {
        // Arrange : Entraînement du 15 août 2026 → Saison en cours, jamais éligible.
        var trainingId = Guid.NewGuid();
        var trainings = new[] { Training(trainingId, new DateTime(2026, 8, 15, 0, 0, 0, DateTimeKind.Utc)) };
        var responses = new[] { Response(trainingId, Guid.NewGuid()) };

        // Act
        var summaries = MembersService.BuildSeasonAnonymizationSummaries(
            trainings, [], responses, [], [], Now);

        // Assert
        Assert.Empty(summaries);
    }

    [Fact]
    public void ReponseDejaAnonymisee_NeCompteoPasEnAttente()
    {
        // Arrange : Réponse déjà anonymisée (UserId null), avec l'audit de ce passage.
        var trainingId = Guid.NewGuid();
        var seasonStart = new DateTime(2024, 7, 1, 0, 0, 0, DateTimeKind.Utc);
        var trainings = new[] { Training(trainingId, new DateTime(2024, 8, 15, 0, 0, 0, DateTimeKind.Utc)) };
        var responses = new[] { Response(trainingId, null) };
        var audits = new[]
        {
            new SeasonAnonymizationRow { SeasonStartDate = seasonStart, PerformedBy = Guid.NewGuid(), PerformedAt = Now },
        };

        // Act
        var summaries = MembersService.BuildSeasonAnonymizationSummaries(
            trainings, [], responses, audits, [], Now);

        // Assert
        var summary = Assert.Single(summaries);
        Assert.Equal(0, summary.PendingResponseCount);
    }

    [Fact]
    public void SaisonAvecHistoriqueMaisSansReponseRestante_ApparaitAvecLeDernierPassage()
    {
        // Arrange : Saison déjà anonymisée (0 Réponse identifiée restante), avec un audit existant.
        var seasonStart = new DateTime(2024, 7, 1, 0, 0, 0, DateTimeKind.Utc);
        var performedAt = new DateTime(2025, 8, 1, 0, 0, 0, DateTimeKind.Utc);
        var adminId = Guid.NewGuid();
        var users = new[] { new UserRow { Id = adminId, DisplayName = "Admin Un" } };
        var audits = new[]
        {
            new SeasonAnonymizationRow { SeasonStartDate = seasonStart, PerformedBy = adminId, PerformedAt = performedAt },
        };

        // Act
        var summaries = MembersService.BuildSeasonAnonymizationSummaries(
            [], [], [], audits, users, Now);

        // Assert
        var summary = Assert.Single(summaries);
        Assert.Equal("Admin Un", summary.LastPerformedByDisplayName);
    }

    [Fact]
    public void PlusieursSaisons_TrieesDeLaPlusRecenteALaPlusAncienne()
    {
        // Arrange
        var trainingRecent = Guid.NewGuid();
        var trainingAncien = Guid.NewGuid();
        var trainings = new[]
        {
            Training(trainingRecent, new DateTime(2024, 8, 15, 0, 0, 0, DateTimeKind.Utc)), // Saison 2024-2025
            Training(trainingAncien, new DateTime(2023, 8, 15, 0, 0, 0, DateTimeKind.Utc)), // Saison 2023-2024
        };
        var responses = new[]
        {
            Response(trainingRecent, Guid.NewGuid()),
            Response(trainingAncien, Guid.NewGuid()),
        };

        // Act
        var summaries = MembersService.BuildSeasonAnonymizationSummaries(
            trainings, [], responses, [], [], Now);

        // Assert
        Assert.Equal(new DateTime(2024, 7, 1, 0, 0, 0, DateTimeKind.Utc), summaries[0].SeasonStartDate);
    }

    [Fact]
    public void PlusieursPassagesPourUneSaison_RetientLePlusRecent()
    {
        // Arrange
        var seasonStart = new DateTime(2024, 7, 1, 0, 0, 0, DateTimeKind.Utc);
        var ancien = new DateTime(2025, 8, 1, 0, 0, 0, DateTimeKind.Utc);
        var recent = new DateTime(2025, 9, 1, 0, 0, 0, DateTimeKind.Utc);
        var audits = new[]
        {
            new SeasonAnonymizationRow { SeasonStartDate = seasonStart, PerformedBy = Guid.NewGuid(), PerformedAt = recent },
            new SeasonAnonymizationRow { SeasonStartDate = seasonStart, PerformedBy = Guid.NewGuid(), PerformedAt = ancien },
        };

        // Act
        var summaries = MembersService.BuildSeasonAnonymizationSummaries([], [], [], audits, [], Now);

        // Assert
        Assert.Equal(recent, Assert.Single(summaries).LastPerformedAt);
    }
}

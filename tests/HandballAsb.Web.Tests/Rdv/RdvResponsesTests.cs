using HandballAsb.Web.Rdv;

namespace HandballAsb.Web.Tests.Rdv;

/// <summary>
/// Tests unitaires de <see cref="RdvResponses"/> — règles de Réponse communes à l'Entraînement et
/// au Match, exercées via l'adapter en mémoire de <see cref="IRdvResponseStore"/> (aucun accès Supabase).
/// </summary>
public class RdvResponsesTests
{
    private static readonly DateTime Now = new(2026, 10, 10, 18, 0, 0, DateTimeKind.Utc);

    private sealed class FixedClock(DateTime utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(utcNow, TimeSpan.Zero);
    }

    private readonly InMemoryRdvResponseStore _store = new();
    private readonly Guid _teamId = Guid.NewGuid();
    private readonly Guid _joueur = Guid.NewGuid();

    private RdvResponses Sut() => new(_store, new FixedClock(Now));

    [Fact]
    public async Task RefuseUnUtilisateurSansAdhesionJoueur_AvecLeNomDeLEquipe()
    {
        // Arrange
        _store.TeamName = "SM";

        // Act
        var ex = await Assert.ThrowsAsync<NotAPlayerException>(() =>
            Sut().RespondAsync(RdvKind.Match, _teamId, _joueur, "present", Now.AddDays(1), () => Task.FromResult(Guid.NewGuid())));

        // Assert
        Assert.Equal("SM", ex.TeamName);
    }

    [Fact]
    public async Task NEcritRienPourUnNonJoueur()
    {
        // Arrange
        var rdvId = Guid.NewGuid();

        // Act
        await Assert.ThrowsAsync<NotAPlayerException>(() =>
            Sut().RespondAsync(RdvKind.Match, _teamId, _joueur, "present", Now.AddDays(1), () => Task.FromResult(rdvId)));

        // Assert
        Assert.Empty(_store.Responses);
    }

    [Fact]
    public async Task RefuseUneReponseSurUnRdvTermine()
    {
        // Arrange
        _store.Players.Add(_joueur);

        // Act
        var act = () => Sut().RespondAsync(
            RdvKind.Training, _teamId, _joueur, "present", Now.AddMinutes(-1), () => Task.FromResult(Guid.NewGuid()));

        // Assert
        await Assert.ThrowsAsync<RdvFinishedException>(act);
    }

    [Fact]
    public async Task ConsidereUnRdvTermineDesQueSonHeureEstAtteinte()
    {
        // Arrange
        _store.Players.Add(_joueur);

        // Act
        var act = () => Sut().RespondAsync(
            RdvKind.Training, _teamId, _joueur, "present", Now, () => Task.FromResult(Guid.NewGuid()));

        // Assert
        await Assert.ThrowsAsync<RdvFinishedException>(act);
    }

    [Fact]
    public async Task NeMaterialiseJamaisUnEntrainementVirtuelRefuse()
    {
        // Arrange
        var materialized = false;

        // Act
        await Assert.ThrowsAsync<NotAPlayerException>(() => Sut().RespondAsync(
            RdvKind.Training, _teamId, _joueur, "present", Now.AddDays(1), () => { materialized = true; return Task.FromResult(Guid.NewGuid()); }));

        // Assert
        Assert.False(materialized);
    }

    [Fact]
    public async Task AccepteUneReponseSurUnMatchSansDateEncoreFixee()
    {
        // Arrange
        _store.Players.Add(_joueur);
        var matchId = Guid.NewGuid();

        // Act
        await Sut().RespondAsync(RdvKind.Match, _teamId, _joueur, "present", null, () => Task.FromResult(matchId));

        // Assert
        Assert.Equal(matchId, _store.Responses.Single().MatchId);
    }

    [Fact]
    public async Task EnregistreLaPremiereReponseSurLeBonRdvPourUnEntrainement()
    {
        // Arrange
        _store.Players.Add(_joueur);
        var trainingId = Guid.NewGuid();

        // Act
        await Sut().RespondAsync(RdvKind.Training, _teamId, _joueur, "present", Now.AddDays(1), () => Task.FromResult(trainingId));

        // Assert
        var response = _store.Responses.Single();
        Assert.Multiple(
            () => Assert.Equal(trainingId, response.TrainingId),
            () => Assert.Null(response.MatchId),
            () => Assert.Equal(_joueur, response.UserId),
            () => Assert.Equal("present", response.Value));
    }

    [Fact]
    public async Task ChangerDAvisMetAJourLaReponseSansCreerDeDoublon()
    {
        // Arrange
        _store.Players.Add(_joueur);
        var matchId = Guid.NewGuid();
        await Sut().RespondAsync(RdvKind.Match, _teamId, _joueur, "present", Now.AddDays(1), () => Task.FromResult(matchId));

        // Act
        await Sut().RespondAsync(RdvKind.Match, _teamId, _joueur, "absent", Now.AddDays(1), () => Task.FromResult(matchId));

        // Assert
        Assert.Equal("absent", _store.Responses.Single().Value);
    }

    [Fact]
    public async Task PasserAbsentRetireLaSelectionDuJoueurPourUnMatch()
    {
        // Arrange
        _store.Players.Add(_joueur);
        var matchId = Guid.NewGuid();
        await Sut().RespondAsync(RdvKind.Match, _teamId, _joueur, "present", Now.AddDays(1), () => Task.FromResult(matchId));
        var responseId = _store.Responses.Single().Id;
        _store.SelectedResponseIds.Add(responseId);

        // Act
        await Sut().RespondAsync(RdvKind.Match, _teamId, _joueur, "absent", Now.AddDays(1), () => Task.FromResult(matchId));

        // Assert
        Assert.DoesNotContain(responseId, _store.SelectedResponseIds);
    }

    [Fact]
    public async Task RedireSaPresenceConserveLaSelectionDuJoueur()
    {
        // Arrange
        _store.Players.Add(_joueur);
        var matchId = Guid.NewGuid();
        await Sut().RespondAsync(RdvKind.Match, _teamId, _joueur, "present", Now.AddDays(1), () => Task.FromResult(matchId));
        var responseId = _store.Responses.Single().Id;
        _store.SelectedResponseIds.Add(responseId);

        // Act
        await Sut().RespondAsync(RdvKind.Match, _teamId, _joueur, "present", Now.AddDays(1), () => Task.FromResult(matchId));

        // Assert
        Assert.Contains(responseId, _store.SelectedResponseIds);
    }

    [Fact]
    public async Task AnnulerSaReponseLaSupprimeEtLeJoueurRedevientSansReponse()
    {
        // Arrange
        _store.Players.Add(_joueur);
        var trainingId = Guid.NewGuid();
        await Sut().RespondAsync(RdvKind.Training, _teamId, _joueur, "present", Now.AddDays(1), () => Task.FromResult(trainingId));

        // Act
        await Sut().CancelResponseAsync(RdvKind.Training, trainingId, Now.AddDays(1), _joueur);

        // Assert
        Assert.Empty(_store.Responses);
    }

    [Fact]
    public async Task AnnulerSaReponseNeToucheQueLaReponseDuJoueurCourant()
    {
        // Arrange
        var autreJoueur = Guid.NewGuid();
        _store.Players.Add(_joueur);
        _store.Players.Add(autreJoueur);
        var matchId = Guid.NewGuid();
        await Sut().RespondAsync(RdvKind.Match, _teamId, _joueur, "present", Now.AddDays(1), () => Task.FromResult(matchId));
        await Sut().RespondAsync(RdvKind.Match, _teamId, autreJoueur, "present", Now.AddDays(1), () => Task.FromResult(matchId));

        // Act
        await Sut().CancelResponseAsync(RdvKind.Match, matchId, Now.AddDays(1), _joueur);

        // Assert
        Assert.Equal(autreJoueur, _store.Responses.Single().UserId);
    }

    [Fact]
    public async Task RefuseDAnnulerSaReponseSurUnRdvTermine()
    {
        // Arrange
        _store.Players.Add(_joueur);
        var matchId = Guid.NewGuid();
        await Sut().RespondAsync(RdvKind.Match, _teamId, _joueur, "present", Now.AddDays(1), () => Task.FromResult(matchId));

        // Act
        var act = () => Sut().CancelResponseAsync(RdvKind.Match, matchId, Now.AddHours(-1), _joueur);

        // Assert
        await Assert.ThrowsAsync<RdvFinishedException>(act);
    }

    [Fact]
    public async Task UneReponseRefuseeSurRdvTermineResteInchangee()
    {
        // Arrange
        _store.Players.Add(_joueur);
        var matchId = Guid.NewGuid();
        await Sut().RespondAsync(RdvKind.Match, _teamId, _joueur, "present", Now.AddDays(1), () => Task.FromResult(matchId));

        // Act
        await Assert.ThrowsAsync<RdvFinishedException>(() =>
            Sut().RespondAsync(RdvKind.Match, _teamId, _joueur, "absent", Now.AddHours(-1), () => Task.FromResult(matchId)));

        // Assert
        Assert.Equal("present", _store.Responses.Single().Value);
    }

    [Fact]
    public async Task EnregistreLaPremiereReponseSurLeBonRdvPourUnMatch()
    {
        // Arrange
        _store.Players.Add(_joueur);
        var matchId = Guid.NewGuid();

        // Act
        await Sut().RespondAsync(RdvKind.Match, _teamId, _joueur, "present", Now.AddDays(1), () => Task.FromResult(matchId));

        // Assert
        var response = _store.Responses.Single();
        Assert.Multiple(
            () => Assert.Equal(matchId, response.MatchId),
            () => Assert.Null(response.TrainingId));
    }

    [Fact]
    public async Task ChangerDAvisPersisteLaReponseModifiee()
    {
        // Arrange
        _store.Players.Add(_joueur);
        var matchId = Guid.NewGuid();
        await Sut().RespondAsync(RdvKind.Match, _teamId, _joueur, "present", Now.AddDays(1), () => Task.FromResult(matchId));

        // Act
        await Sut().RespondAsync(RdvKind.Match, _teamId, _joueur, "absent", Now.AddDays(1), () => Task.FromResult(matchId));

        // Assert
        var updated = Assert.Single(_store.UpdatedResponses);
        Assert.Equal("absent", updated.Value);
    }
}

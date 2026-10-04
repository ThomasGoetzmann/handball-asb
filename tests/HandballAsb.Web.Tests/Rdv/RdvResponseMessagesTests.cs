using HandballAsb.Web.Rdv;

namespace HandballAsb.Web.Tests.Rdv;

/// <summary>
/// Tests unitaires de <see cref="RdvResponseMessages"/> — messages montrés au Joueur quand répondre
/// à un Rdv, ou annuler sa Réponse, échoue. Pure, donc testable directement.
/// </summary>
public class RdvResponseMessagesTests
{
    [Fact]
    public void Respond_NonJoueur_NommeLEquipeEtLaReponseTentee()
    {
        // Arrange
        var ex = new NotAPlayerException("SM");

        // Act
        var message = RdvResponseMessages.Respond(ex, RdvKind.Match, "present");

        // Assert
        Assert.Equal(
            "Impossible de se marquer Présent. Ton utilisateur n'est pas configuré en tant que 'Joueur' pour l'équipe SM.",
            message);
    }

    [Fact]
    public void Respond_NonJoueurQuiVoulaitEtreAbsent_ParleDAbsent()
    {
        // Arrange
        var ex = new NotAPlayerException("SM");

        // Act
        var message = RdvResponseMessages.Respond(ex, RdvKind.Training, "absent");

        // Assert
        Assert.StartsWith("Impossible de se marquer Absent.", message);
    }

    [Fact]
    public void Respond_MatchTermine_DitQueCeMatchEstTermine()
    {
        // Arrange
        var ex = new RdvFinishedException();

        // Act
        var message = RdvResponseMessages.Respond(ex, RdvKind.Match, "present");

        // Assert
        Assert.Equal("Impossible d'enregistrer la réponse : ce Match est déjà terminé.", message);
    }

    [Fact]
    public void Respond_EntrainementTermine_DitQueCetEntrainementEstTermine()
    {
        // Arrange
        var ex = new RdvFinishedException();

        // Act
        var message = RdvResponseMessages.Respond(ex, RdvKind.Training, "present");

        // Assert
        Assert.Equal("Impossible d'enregistrer la réponse : cet Entraînement est déjà terminé.", message);
    }

    [Fact]
    public void Respond_ErreurInattendue_DonneUnMessageGenerique()
    {
        // Arrange
        var ex = new InvalidOperationException("boom");

        // Act
        var message = RdvResponseMessages.Respond(ex, RdvKind.Match, "present");

        // Assert
        Assert.Equal("Impossible d'enregistrer la réponse.", message);
    }

    [Fact]
    public void CancelResponse_EntrainementTermine_DitQueCetEntrainementEstTermine()
    {
        // Arrange
        var ex = new RdvFinishedException();

        // Act
        var message = RdvResponseMessages.CancelResponse(ex, RdvKind.Training);

        // Assert
        Assert.Equal("Impossible d'annuler la réponse : cet Entraînement est déjà terminé.", message);
    }

    [Fact]
    public void CancelResponse_ErreurInattendue_DonneUnMessageGenerique()
    {
        // Arrange
        var ex = new InvalidOperationException("boom");

        // Act
        var message = RdvResponseMessages.CancelResponse(ex, RdvKind.Match);

        // Assert
        Assert.Equal("Impossible d'annuler la réponse.", message);
    }
}

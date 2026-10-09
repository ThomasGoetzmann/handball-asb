using Bunit;
using HandballAsb.Web.Components.Members;
using HandballAsb.Web.Models;

namespace HandballAsb.Web.Tests.Ui;

/// <summary>Parcours Inscrire (issue #181) : validation groupée à la soumission (résolution #175).</summary>
public sealed class MemberCreateFormTests : ComponentTestContext
{
    [Fact]
    public void SoumettreSansRole_AfficheLErreurGroupeeEtGardeLaSaisie()
    {
        // Arrange
        var cut = Render<MemberCreateForm>(parameters => parameters
            .Add(form => form.Teams, Array.Empty<TeamRow>())
            .Add(form => form.OnCreated, () => { }));
        cut.Find(".members-inscrire-button").Click();
        cut.Find(".member-wizard-form input[type=email]").Input("membre@example.test");
        cut.Find(".member-wizard-form input[type=text]").Input("Recrue");

        // Act
        cut.FindAll(".member-wizard-form button").Single(button => button.TextContent == "Créer l'Inscription").Click();

        // Assert : pas de récapitulatif atteint, donc aucun appel à create-user.
        Assert.Multiple(
            () => Assert.Contains("Coche au moins un Rôle.", cut.Find(".member-wizard-error-banner").TextContent),
            () => Assert.Equal("Recrue", cut.Find(".member-wizard-form input[type=text]").GetAttribute("value")));
    }
}

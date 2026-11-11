using Bunit;
using HandballAsb.Web.Components;

namespace HandballAsb.Web.Tests.Ui;

/// <summary>Champ mot de passe du formulaire de connexion selon l'identifiant saisi.</summary>
public sealed class LoginFormTests : ComponentTestContext
{
    [Theory]
    [InlineData("admin")]
    [InlineData("ADMIN")]
    [InlineData(" Entr ")]
    public void AliasSaisi_AfficheLeChampMotDePasse(string alias)
    {
        // Arrange
        var cut = Render<LoginForm>();

        // Act
        cut.Find("input[type=text]").Input(alias);

        // Assert
        Assert.Single(cut.FindAll("input[type=password]"));
    }

    [Fact]
    public void EmailOrdinaire_MasqueLeChampMotDePasse()
    {
        // Arrange
        var cut = Render<LoginForm>();

        // Act
        cut.Find("input[type=text]").Input("joueur@example.test");

        // Assert
        Assert.Empty(cut.FindAll("input[type=password]"));
    }
}

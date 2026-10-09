using Bunit;
using HandballAsb.Web.Auth;
using HandballAsb.Web.Pages;

namespace HandballAsb.Web.Tests.Ui;

/// <summary>Formulaire « Annuler des Entraînements » (issue #21).</summary>
public sealed class TrainingCancellationPageTests : ComponentTestContext
{
    [Fact]
    public void DateDeDebutApresLaDateDeFin_AligneLaDateDeFin_MaisPasQuandElleResteAvant()
    {
        // Arrange : Entraîneur d'une seule Équipe, date de fin par défaut = aujourd'hui.
        SignIn(hasMembership: true, Permissions.GererRdv);
        AccessStore.TeamOptions.Add(new TeamOption(Guid.NewGuid(), "SM", IsPlayer: false, IsCoachOrAdmin: true));
        var cut = Render<TrainingCancellation>();
        var laterStart = DateTime.Today.AddDays(20).ToString("yyyy-MM-dd");
        var earlierStart = DateTime.Today.AddDays(10).ToString("yyyy-MM-dd");

        // Act
        cut.Find(".start-date").Change(laterStart);
        var endDateAfterLaterStart = cut.Find(".end-date").GetAttribute("value");
        cut.Find(".start-date").Change(earlierStart);
        var endDateAfterEarlierStart = cut.Find(".end-date").GetAttribute("value");

        // Assert
        Assert.Multiple(
            () => Assert.Equal(laterStart, endDateAfterLaterStart),
            () => Assert.Equal(laterStart, endDateAfterEarlierStart));
    }
}

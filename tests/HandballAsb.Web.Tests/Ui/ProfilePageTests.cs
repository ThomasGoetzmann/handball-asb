using Bunit;
using HandballAsb.Web.Auth;
using HandballAsb.Web.Layout;
using HandballAsb.Web.Models;
using Microsoft.AspNetCore.Components;
using ProfilePage = HandballAsb.Web.Pages.Profile;

namespace HandballAsb.Web.Tests.Ui;

/// <summary>Page Profil (spec #56) : email en lecture seule, Adhésions actives, nom d'affichage.</summary>
public sealed class ProfilePageTests : ComponentTestContext
{
    private static readonly Guid PlayerRoleId = Guid.NewGuid();
    private static readonly Guid CoachRoleId = Guid.NewGuid();

    private readonly Guid _userId;

    public ProfilePageTests()
    {
        SignIn(hasMembership: true, Permissions.RenseignerPresence);
        _userId = ((AuthSessionState.Authenticated)AuthSession.Current).UserId;
        ProfileStore.Users.Add(new UserRow { Id = _userId, DisplayName = "Test" });
        ProfileStore.RoleNames[PlayerRoleId] = "player";
        ProfileStore.RoleNames[CoachRoleId] = "coach";
    }

    [Fact]
    public void Email_EstAfficheEnLectureSeule()
    {
        // Act
        var cut = Render<ProfilePage>();

        // Assert
        Assert.Equal("test@example.com", cut.Find(".profile-readonly span").TextContent);
    }

    [Fact]
    public void AdhesionJoueurSeule_CocheJoueurEtPasEntraineur()
    {
        // Arrange
        var teamId = Guid.NewGuid();
        ProfileStore.TeamNames[teamId] = "SM";
        ProfileStore.Memberships.Add(new MembershipRow { Id = Guid.NewGuid(), UserId = _userId, TeamId = teamId, RoleId = PlayerRoleId });

        // Act
        var cells = Render<ProfilePage>().FindAll(".memberships-table tbody tr td");

        // Assert
        Assert.Multiple(
            () => Assert.Equal("SM", cells[0].TextContent),
            () => Assert.NotNull(cells[1].QuerySelector("i.bi-check-lg")),
            () => Assert.NotNull(cells[2].QuerySelector("i.bi-x-lg")));
    }

    [Fact]
    public void NomDAffichageVide_AfficheLErreurDeValidation()
    {
        // Arrange
        var cut = Render<ProfilePage>();
        cut.Find(".profile-panel input[type=text]").Input("   ");

        // Act
        cut.Find(".profile-panel > button").Click();

        // Assert
        Assert.Contains("vide", cut.Find(".profile-panel .error").TextContent);
    }

    [Fact]
    public void Enregistrer_MetAJourLeNomDeLEnTeteSansRecharger()
    {
        // Arrange : la page rendue dans le layout, qui affiche le nom dans l'en-tête.
        Navigation.NavigateTo("/profil");
        var cut = Render<AppLayout>(parameters => parameters
            .Add(layout => layout.Body, (RenderFragment)(builder =>
            {
                builder.OpenComponent<ProfilePage>(0);
                builder.CloseComponent();
            })));
        cut.Find(".profile-panel input[type=text]").Input("Nouveau nom");

        // Act
        cut.Find(".profile-panel > button").Click();

        // Assert
        cut.WaitForAssertion(() => Assert.Contains("Nouveau nom", cut.Find(".user-name").TextContent));
    }
}

using Microsoft.Playwright;

namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// Écran de connexion à l'état anonyme — reconnexion self-service (issue #53), contre le vrai
/// projet Supabase. Le cas d'un email déjà enregistré est exercé implicitement par `LoginAsync`,
/// utilisé par tous les autres tests Playwright ; seul le cas négatif (email inconnu) est testé ici.
/// </summary>
[Collection(BackendFixtureCollection.Name)]
public sealed class AuthScreenTests(TrainingScreenFixture fixture)
{
    [Fact]
    public async Task Connect_WithUnknownEmail_ShowsAccountCreationMessage()
    {
        // Arrange
        var page = await fixture.Browser.NewPageAsync();
        var unknownEmail = $"inconnu-{Guid.NewGuid():N}@example.com";
        try
        {
            await page.GotoAsync(TrainingScreenFixture.BaseUrl);
            await page.WaitForURLAsync("**/login");

            // Act
            await page.FillAsync(".login input[autocomplete=username]", unknownEmail);
            await page.ClickAsync("button[type=submit]");

            // Assert
            await Assertions.Expect(page.Locator(".error"))
                .ToHaveTextAsync("Cet email n'est pas encore enregistré. Demande à ton entraîneur ou à l'admin de créer ton compte.");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}

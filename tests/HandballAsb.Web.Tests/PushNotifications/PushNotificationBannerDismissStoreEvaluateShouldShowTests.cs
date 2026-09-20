using HandballAsb.Web.PushNotifications;

namespace HandballAsb.Web.Tests.PushNotifications;

/// <summary>
/// Tests unitaires de <c>PushNotificationBannerDismissStore.EvaluateShouldShow</c> (issue #188) —
/// pure, aucun accès localStorage, donc testable directement.
/// </summary>
public class PushNotificationBannerDismissStoreEvaluateShouldShowTests
{
    [Fact]
    public void SansHistoriqueDeDismissRetourneTrue()
    {
        // Arrange : aucun dismiss enregistré, cas d'un Utilisateur qui n'a jamais vu le bandeau.

        // Act
        var shouldShow = PushNotificationBannerDismissStore.EvaluateShouldShow(
            dismissCount: 0, lastDismissedAtUtc: null, nowUtc: new DateTime(2026, 9, 20, 8, 0, 0, DateTimeKind.Utc));

        // Assert
        Assert.True(shouldShow);
    }

    [Fact]
    public void DismissRecentRetourneFalse()
    {
        // Arrange : "Plus tard" cliqué il y a 2 jours — encore dans la fenêtre de snooze de 7 jours.
        var now = new DateTime(2026, 9, 20, 8, 0, 0, DateTimeKind.Utc);
        var lastDismissedAt = now.AddDays(-2);

        // Act
        var shouldShow = PushNotificationBannerDismissStore.EvaluateShouldShow(
            dismissCount: 1, lastDismissedAtUtc: lastDismissedAt, nowUtc: now);

        // Assert
        Assert.False(shouldShow);
    }

    [Fact]
    public void DismissDePlusDe7JoursRetourneTrue()
    {
        // Arrange : "Plus tard" cliqué il y a 8 jours — la fenêtre de snooze de 7 jours est passée.
        var now = new DateTime(2026, 9, 20, 8, 0, 0, DateTimeKind.Utc);
        var lastDismissedAt = now.AddDays(-8);

        // Act
        var shouldShow = PushNotificationBannerDismissStore.EvaluateShouldShow(
            dismissCount: 1, lastDismissedAtUtc: lastDismissedAt, nowUtc: now);

        // Assert
        Assert.True(shouldShow);
    }

    [Fact]
    public void TroisiemeDismissAtteintRetourneFalseMemeApres7Jours()
    {
        // Arrange : 3e "Plus tard" déjà enregistré (plafond, spec #188), snooze pourtant écoulé —
        // le plafond prévaut, jamais de réapparition sur cet appareil.
        var now = new DateTime(2026, 9, 20, 8, 0, 0, DateTimeKind.Utc);
        var lastDismissedAt = now.AddDays(-30);

        // Act
        var shouldShow = PushNotificationBannerDismissStore.EvaluateShouldShow(
            dismissCount: 3, lastDismissedAtUtc: lastDismissedAt, nowUtc: now);

        // Assert
        Assert.False(shouldShow);
    }
}

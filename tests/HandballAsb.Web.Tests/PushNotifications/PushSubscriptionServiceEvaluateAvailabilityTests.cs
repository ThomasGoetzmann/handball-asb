using HandballAsb.Web.PushNotifications;

namespace HandballAsb.Web.Tests.PushNotifications;

/// <summary>
/// Tests unitaires de <c>PushSubscriptionService.EvaluateAvailability</c> (issue #101) —
/// pure, aucun accès navigateur/Supabase, donc testable directement.
/// </summary>
public class PushSubscriptionServiceEvaluateAvailabilityTests
{
    [Fact]
    public void SansPushManagerRetourneUnsupported()
    {
        // Arrange : Safari classique (onglet, PWA non installée) — cf. issue #87.

        // Act
        var availability = PushSubscriptionService.EvaluateAvailability(
            hasServiceWorker: true, hasPushManager: false, notificationPermission: "default");

        // Assert
        Assert.Equal(PushAvailability.Unsupported, availability);
    }

    [Fact]
    public void AvecServiceWorkerEtPushManagerRetourneAvailable()
    {
        // Arrange : PWA installée, permission jamais demandée.

        // Act
        var availability = PushSubscriptionService.EvaluateAvailability(
            hasServiceWorker: true, hasPushManager: true, notificationPermission: "default");

        // Assert
        Assert.Equal(PushAvailability.Available, availability);
    }

    [Fact]
    public void PermissionDejaRefuseeRetournePermissionDenied()
    {
        // Arrange : Utilisateur a déjà refusé la permission navigateur — la re-proposer
        // échouerait silencieusement (le navigateur ne réaffiche pas le prompt).

        // Act
        var availability = PushSubscriptionService.EvaluateAvailability(
            hasServiceWorker: true, hasPushManager: true, notificationPermission: "denied");

        // Assert
        Assert.Equal(PushAvailability.PermissionDenied, availability);
    }
}

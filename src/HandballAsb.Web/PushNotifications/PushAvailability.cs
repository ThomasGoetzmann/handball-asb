namespace HandballAsb.Web.PushNotifications;

/// <summary>
/// Résultat de <see cref="PushSubscriptionService.EvaluateAvailability"/> — état de l'action
/// "Activer les notifications" pour le navigateur/appareil courant (issue #101).
/// </summary>
public enum PushAvailability
{
    /// <summary>API Push absente (ex. Safari iOS hors PWA installée, cf. issue #87) — action masquée.</summary>
    Unsupported,

    /// <summary>API Push disponible — l'action "Activer les notifications" peut être proposée.</summary>
    Available,

    /// <summary>Permission navigateur déjà refusée — le prompt ne se réaffichera pas.</summary>
    PermissionDenied,
}

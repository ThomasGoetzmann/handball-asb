using HandballAsb.Web.Models;
using Supabase.Postgrest;

namespace HandballAsb.Web.PushNotifications;

/// <summary>
/// Opt-in Joueur aux notifications push (issue #101) : abonnement du navigateur au Web Push
/// standard, stocké côté serveur.
/// </summary>
public sealed class PushSubscriptionService
{
    private readonly Supabase.Client _client;
    private readonly PushInterop _pushInterop;
    private readonly string _vapidPublicKey;

    public PushSubscriptionService(Supabase.Client client, PushInterop pushInterop, string vapidPublicKey)
    {
        _client = client;
        _pushInterop = pushInterop;
        _vapidPublicKey = vapidPublicKey;
    }

    /// <summary>Disponibilité de l'action "Activer les notifications" pour le navigateur courant.</summary>
    public async Task<PushAvailability> GetAvailabilityAsync()
    {
        var capabilities = await _pushInterop.GetCapabilitiesAsync();
        return EvaluateAvailability(
            capabilities.HasServiceWorker, capabilities.HasPushManager, capabilities.NotificationPermission);
    }

    /// <summary>Un abonnement existe déjà pour ce navigateur/appareil (bouton déjà activé).</summary>
    public async Task<bool> IsSubscribedAsync() => await _pushInterop.GetExistingSubscriptionAsync() is not null;

    /// <summary>
    /// Demande la permission navigateur, souscrit au Web Push et stocke l'abonnement (issue #101).
    /// Retourne <see langword="false"/> si la permission est refusée — sans lever d'exception,
    /// c'est un refus normal de l'Utilisateur, pas une erreur.
    /// </summary>
    public async Task<bool> EnableAsync(Guid userId)
    {
        var subscription = await _pushInterop.SubscribeAsync(_vapidPublicKey);
        if (subscription is null)
        {
            return false;
        }

        var insert = new PushSubscriptionInsert
        {
            UserId = userId,
            Endpoint = subscription.Endpoint,
            P256dh = subscription.P256dh,
            Auth = subscription.Auth,
        };

        try
        {
            // on conflict (endpoint) : un abonnement déjà existant pour ce navigateur/appareil
            // est mis à jour, pas dupliqué (spec issue #101).
            // Utiliser PushSubscriptionInsert au lieu de PushSubscriptionRow pour ne pas envoyer
            // l'id au serveur — cela laisse PostgreSQL générer l'UUID via gen_random_uuid().
            await _client.From<PushSubscriptionInsert>().Upsert(insert, new QueryOptions { OnConflict = "endpoint" });
            return true;
        }
        catch (Exception ex)
        {
            // Laisser l'exception remonter mais avec plus de contexte pour debugger
            throw new InvalidOperationException(
                $"Erreur lors de l'Upsert de la subscription push (endpoint: {subscription.Endpoint?.Substring(0, Math.Min(50, subscription.Endpoint?.Length ?? 0))}...): {ex.Message}",
                ex);
        }
    }

    /// <summary>
    /// Décide si l'action "Activer les notifications" doit être proposée, à partir des capacités
    /// du navigateur (issue #101 : ne pas bloquer le flux si l'API n'est pas disponible, ex. Safari
    /// iOS hors PWA installée — cf. issue #87). Pure — testée directement en unitaire.
    /// </summary>
    internal static PushAvailability EvaluateAvailability(
        bool hasServiceWorker, bool hasPushManager, string notificationPermission)
    {
        if (!hasServiceWorker || !hasPushManager)
        {
            return PushAvailability.Unsupported;
        }

        return notificationPermission == "denied" ? PushAvailability.PermissionDenied : PushAvailability.Available;
    }
}

using Microsoft.JSInterop;

namespace HandballAsb.Web.PushNotifications;

/// <summary>
/// Persiste le compteur de dismiss du bandeau d'incitation aux notifications push sur l'accueil
/// (issue #188) en localStorage — même approche que <see cref="Device.DevicePreferences"/> :
/// <see cref="IJSInProcessRuntime"/> pour un accès synchrone, disponible seulement en Blazor
/// WebAssembly. Deux clés séparées (compteur + date) plutôt qu'un objet JSON, comme les autres
/// stores de préférences du projet qui n'en ont jamais eu besoin jusqu'ici.
/// </summary>
public sealed class PushNotificationBannerDismissStore
{
    private const string DismissCountKey = "handball-asb.preferences.push-banner-dismiss-count";
    private const string LastDismissedAtKey = "handball-asb.preferences.push-banner-last-dismissed-at";
    private const int MaxDismissCount = 3;
    private static readonly TimeSpan SnoozeDuration = TimeSpan.FromDays(7);

    private readonly IJSInProcessRuntime _jsRuntime;

    public PushNotificationBannerDismissStore(IJSInProcessRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    public bool ShouldShow() => EvaluateShouldShow(LoadDismissCount(), LoadLastDismissedAtUtc(), DateTime.UtcNow);

    /// <summary>Enregistre un clic "Plus tard" : incrémente le compteur, jamais réinitialisé (issue #188).</summary>
    public void RecordDismiss()
    {
        var count = LoadDismissCount() + 1;
        try
        {
            _jsRuntime.InvokeVoid("localStorage.setItem", DismissCountKey, count.ToString());
            _jsRuntime.InvokeVoid("localStorage.setItem", LastDismissedAtKey, DateTime.UtcNow.ToString("O"));
        }
        catch (JSException)
        {
            // Stockage bloqué : le bandeau reviendra au prochain chargement.
        }
    }

    private int LoadDismissCount()
    {
        var raw = GetItem(DismissCountKey);
        return int.TryParse(raw, out var count) ? count : 0;
    }

    private DateTime? LoadLastDismissedAtUtc()
    {
        var raw = GetItem(LastDismissedAtKey);
        return DateTime.TryParse(
            raw, null, System.Globalization.DateTimeStyles.RoundtripKind, out var lastDismissedAt)
            ? lastDismissedAt
            : null;
    }

    private string? GetItem(string key)
    {
        try
        {
            return _jsRuntime.Invoke<string?>("localStorage.getItem", key);
        }
        catch (JSException)
        {
            return null;
        }
    }

    /// <summary>
    /// Décide si le bandeau doit être affiché à partir de l'historique de dismiss (issue #188 :
    /// snooze 7 jours, plafond à 3 dismiss, jamais de réinitialisation). Pure — testée directement
    /// en unitaire, même approche que <see cref="PushSubscriptionService.EvaluateAvailability"/>.
    /// </summary>
    internal static bool EvaluateShouldShow(int dismissCount, DateTime? lastDismissedAtUtc, DateTime nowUtc)
    {
        if (dismissCount >= MaxDismissCount)
        {
            return false;
        }

        if (lastDismissedAtUtc is { } lastDismissedAt && nowUtc < lastDismissedAt + SnoozeDuration)
        {
            return false;
        }

        return true;
    }
}

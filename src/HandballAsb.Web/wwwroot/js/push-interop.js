// Petit module JS, appelé depuis C# via IJSRuntime (pas de package tiers) :
// abonnement Web Push du navigateur (issue #101). Le service worker lui-même
// (gestion des événements push/notificationclick) est dans service-worker.published.js,
// jamais importé ici — ce module ne fait que dialoguer avec lui via l'API navigateur.

export function getCapabilities() {
  return {
    hasServiceWorker: "serviceWorker" in navigator,
    hasPushManager: "PushManager" in window,
    notificationPermission: "Notification" in window ? Notification.permission : "denied",
  };
}

export async function getExistingSubscription() {
  if (!("serviceWorker" in navigator)) {
    return null;
  }
  const registration = await navigator.serviceWorker.ready;
  const subscription = await registration.pushManager.getSubscription();
  return subscription ? toSubscriptionDto(subscription) : null;
}

// vapidPublicKey : clé publique VAPID, encodée en base64url (issue #101).
export async function subscribe(vapidPublicKey) {
  const permission = await Notification.requestPermission();
  if (permission !== "granted") {
    return null;
  }

  const registration = await navigator.serviceWorker.ready;
  const subscription = await registration.pushManager.subscribe({
    userVisibleOnly: true,
    applicationServerKey: urlBase64ToUint8Array(vapidPublicKey),
  });
  return toSubscriptionDto(subscription);
}

function toSubscriptionDto(subscription) {
  const json = subscription.toJSON();
  return { endpoint: json.endpoint, p256dh: json.keys.p256dh, auth: json.keys.auth };
}

// Décodage standard base64url → Uint8Array, requis par pushManager.subscribe
// (applicationServerKey n'accepte pas directement une chaîne).
function urlBase64ToUint8Array(base64String) {
  const padding = "=".repeat((4 - (base64String.length % 4)) % 4);
  const base64 = (base64String + padding).replace(/-/g, "+").replace(/_/g, "/");
  const rawData = window.atob(base64);
  return Uint8Array.from([...rawData].map((char) => char.charCodeAt(0)));
}

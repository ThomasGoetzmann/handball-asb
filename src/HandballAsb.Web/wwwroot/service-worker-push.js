// Gestion des notifications push (issue #101), importée à la fois par service-worker.js (dev,
// servi tel quel par `dotnet run`) et service-worker.published.js (dont le contenu remplace
// service-worker.js à la publication) : le comportement doit être identique dans les deux cas,
// contrairement au cache hors-ligne (désactivé en dev, cf. service-worker.js).

self.addEventListener('push', event => event.waitUntil(onPush(event)));
self.addEventListener('notificationclick', event => event.waitUntil(onNotificationClick(event)));

// Payload JSON attendu { title, body, url }, `url` pointant sur l'écran du Rdv concerné
// (ex. /trainings, /matches) — construit côté émetteur, jamais ici.
// Payload absent ou invalide : notification générique plutôt qu'un échec silencieux.
async function onPush(event) {
    let payload = { title: 'handball-asb', body: '', url: '/' };
    try {
        payload = { ...payload, ...event.data?.json() };
    } catch { /* payload non-JSON : on garde la notification générique */ }

    await self.registration.showNotification(payload.title, {
        body: payload.body,
        icon: './img/icon-192.png',
        data: { url: payload.url },
    });
}

// Ouvre l'app sur l'écran du Rdv concerné au clic ; réutilise un onglet déjà ouvert s'il y en a un,
// plutôt que d'en empiler un nouveau.
async function onNotificationClick(event) {
    event.notification.close();
    const url = new URL(event.notification.data?.url || '/', self.location.origin).href;

    const clients = await self.clients.matchAll({ type: 'window', includeUncontrolled: true });
    const existing = clients.find(client => client.url === url);
    if (existing) {
        return existing.focus();
    }

    const client = clients[0];
    if (client) {
        await client.navigate(url);
        return client.focus();
    }

    return self.clients.openWindow(url);
}

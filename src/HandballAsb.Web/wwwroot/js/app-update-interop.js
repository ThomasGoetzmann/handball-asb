// Mise à jour de l'app installée (issue #210) :
// le nouveau service worker reste en attente tant que l'ancien contrôle une page.

// null : pas de service worker (dev, navigateur sans support).
// true : une nouvelle version est installée et attend d'être activée.
export async function checkForUpdate() {
  if (!("serviceWorker" in navigator)) {
    return null;
  }
  const registration = await navigator.serviceWorker.getRegistration();
  if (!registration) {
    return null;
  }
  await registration.update();
  if (registration.installing) {
    await waitForInstallEnd(registration.installing);
  }
  return registration.waiting !== null;
}

// Le nouveau worker télécharge toute l'app avant de passer en attente.
function waitForInstallEnd(worker) {
  return new Promise(resolve => {
    worker.addEventListener("statechange", () => {
      if (worker.state === "installed" || worker.state === "redundant") {
        resolve();
      }
    });
  });
}

// Active la nouvelle version, puis recharge l'app dessus.
export async function applyUpdate() {
  const registration = await navigator.serviceWorker.getRegistration();
  if (!registration?.waiting) {
    location.reload();
    return;
  }
  navigator.serviceWorker.addEventListener("controllerchange", () => location.reload(), { once: true });
  // Filet de sécurité : certaines versions de WebKit ne déclenchent pas controllerchange.
  setTimeout(() => location.reload(), 3000);
  registration.waiting.postMessage({ type: "SKIP_WAITING" });
}

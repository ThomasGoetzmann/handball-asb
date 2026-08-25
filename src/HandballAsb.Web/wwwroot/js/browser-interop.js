// Petit module JS, appelé depuis C# via IJSRuntime (pas de package tiers) : lecture/
// nettoyage de l'URL, pour la réception du lien magique (§5.2). La persistance de la
// session (localStorage) ne passe pas par ce module : elle doit être *synchrone* (le SDK
// Supabase l'exige, voir Auth/BrowserSessionPersistence.cs) et appelle donc directement
// les fonctions globales `localStorage.getItem/setItem/removeItem` via IJSInProcessRuntime,
// sans passer par un module ES (import dynamique = toujours asynchrone).

export function getCurrentUrl() {
  return window.location.href;
}

export function getOrigin() {
  return window.location.origin;
}

// Retire les tokens du fragment d'URL après traitement par GetSessionFromUrl,
// pour ne pas les laisser visibles dans la barre d'adresse / l'historique.
export function clearUrlFragment() {
  const url = window.location.pathname + window.location.search;
  window.history.replaceState(null, "", url);
}

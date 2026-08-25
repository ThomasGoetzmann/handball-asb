// Petit module JS, appelé depuis C# via IJSRuntime (pas de package tiers) :
// lit et nettoie l'URL, pour la réception du lien magique (§5.2).
// La persistance de session (localStorage) ne passe pas par ce module,
// car elle doit être synchrone (exigence du SDK Supabase, voir BrowserSessionPersistence.cs).
// Elle appelle donc directement `localStorage.getItem/setItem/removeItem` via IJSInProcessRuntime,
// sans passer par un module ES (toujours asynchrone en import dynamique).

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

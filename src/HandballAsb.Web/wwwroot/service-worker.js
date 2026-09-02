// In development, always fetch from the network and do not enable offline support.
// This is because caching would make development more difficult (changes would not
// be reflected on the first load after each change).
self.addEventListener('fetch', () => { });

// Push (issue #101) doit fonctionner en dev comme en publié — voir service-worker-push.js.
self.importScripts('./service-worker-push.js');

# Recherche : faisabilité de notifications push natives via PWA installée (Android/iOS)

Date de la recherche : 2026-08-29
Contexte : éclairer le ticket GitHub #87 "Faisabilité des notifications push natives" (repo `handball-asb`). Ce ticket débloque l'issue #88 "Décider le déclenchement et le contenu des notifications aux non-répondants". Une alternative pour un besoin voisin (notifier les Sélectionnés pour un Match) a déjà été validée dans l'issue #89 : un message WhatsApp pré-rédigé, copié-collé manuellement. Ce document rapporte des faits sourcés et propose un verdict argumenté en fin de document, sans trancher unilatéralement à la place de l'équipe.

Hypothèse d'hébergement couverte : Blazor WebAssembly compilé en PWA installable (service worker généré par le template Blazor PWA), hébergé sur **Azure Static Web Apps (plan Free)**, backend **Supabase (plan Free)** — Postgres + Auth + Edge Functions (Deno).

---

## 1. Support côté Android / Chrome (référence de comparaison)

- Le Push API et la Notifications API sont standardisés depuis 2016 par le W3C Web Applications Working Group, et supportés par Chrome depuis la version 42+ — support mature et ancien. Source : [web.dev — Push notifications are now supported cross-browser](https://web.dev/blog/push-notifications-in-all-modern-browsers).
- Sur Android/Chrome, **l'installation de la PWA sur l'écran d'accueil n'est pas une condition stricte** : un utilisateur peut s'abonner aux notifications push directement depuis un onglet Chrome, sans passer par "Ajouter à l'écran d'accueil". L'installation reste recommandée pour l'expérience "app-like" (icône, mode standalone) mais n'est pas un prérequis technique pour `pushManager.subscribe()`. Source : synthèse de recherche générale (MDN Push API, web.dev), voir aussi discussion communautaire Google Chrome ([support.google.com/chrome/thread/168115930](https://support.google.com/chrome/thread/168115930)).
- Le flux technique standard : `navigator.serviceWorker` + `PushManager.subscribe()` avec la clé publique VAPID → obtention d'un `PushSubscription` (endpoint + clés `p256dh`/`auth`) → envoi de ce subscription au serveur applicatif. Source : [MDN — Push API](https://developer.mozilla.org/en-US/docs/Web/API/Push_API), [MDN — PushManager.subscribe()](https://developer.mozilla.org/en-US/docs/Web/API/PushManager/subscribe).
- Chrome n'impose pas de quota strict sur le nombre de messages push non-notification, contrairement à Firefox qui limite ce cas précis. Source : [MDN — Push API](https://developer.mozilla.org/en-US/docs/Web/API/Push_API).

**Constat** : côté Android/Chrome, le Web Push standard (Push API + Notifications API + Service Worker + VAPID) est mature, sans besoin de service tiers propriétaire (ni Firebase Cloud Messaging obligatoire, contrairement à l'ancienne ère GCM/FCM-only). C'est le cas de référence le plus simple.

---

## 2. Support côté iOS Safari

### Version minimale et prérequis

- Web Push pour les web apps est disponible depuis **iOS et iPadOS 16.4** (bêta annoncée le 16 février 2023). Source : [WebKit — Web Push for Web Apps on iOS and iPadOS](https://webkit.org/blog/13878/web-push-for-web-apps-on-ios-and-ipados/), [WebKit Features in Safari 16.4](https://webkit.org/blog/13966/webkit-features-in-safari-16-4/).
- **Condition obligatoire** : l'app web doit être **ajoutée à l'écran d'accueil** ("Add to Home Screen"), avec un fichier manifest configurant `display` en `"standalone"` ou `"fullscreen"`. Sans cette étape, l'abonnement push ne fonctionne pas — ça ne marche pas depuis un onglet Safari classique. Source : [WebKit blog, ibid.](https://webkit.org/blog/13878/web-push-for-web-apps-on-ios-and-ipados/)
- La demande de permission ne peut être déclenchée **qu'en réponse à une interaction utilisateur directe** (ex. clic sur un bouton "S'abonner" fourni par l'app) — pas de demande automatique au chargement de la page. Source : [WebKit blog, ibid.](https://webkit.org/blog/13878/web-push-for-web-apps-on-ios-and-ipados/)
- Aucune adhésion au **Apple Developer Program** n'est requise pour implémenter le Web Push standard (contrairement à l'ancienne API "Safari Push Notifications" pré-16.4, qui nécessitait un compte développeur et un certificat "Website Push"). Source : synthèse recherche croisant [développeur Apple forums](https://developer.apple.com/forums/thread/767613) et documentation WebKit — **point à considérer avec une réserve méthodologique** : pas de confirmation officielle explicite trouvée sur une page Apple Developer dédiée dans le temps imparti à cette recherche, uniquement des sources secondaires convergentes.

### Fonctionnement en arrière-plan et intégration système

- Une fois abonnée, l'app reçoit les notifications **exactement comme les apps natives** : affichage sur l'écran verrouillé, dans le Centre de notifications, et sur l'Apple Watch appairée. Source : [WebKit blog, ibid.](https://webkit.org/blog/13878/web-push-for-web-apps-on-ios-and-ipados/)
- Web Push sur iOS/iPadOS utilise **le même service Apple Push Notification (APNs)** que les notifications natives — la livraison passe donc par l'infrastructure Apple en coulisses, de façon transparente pour le développeur (pas de configuration APNs manuelle nécessaire côté serveur applicatif, contrairement au push natif classique). Source : [WebKit blog, ibid.](https://webkit.org/blog/13878/web-push-for-web-apps-on-ios-and-ipados/)
- Intégration avec les modes **Focus** d'iOS : l'utilisateur peut filtrer précisément quand il reçoit les notifications, réglages synchronisés entre appareils. Source : [WebKit blog, ibid.](https://webkit.org/blog/13878/web-push-for-web-apps-on-ios-and-ipados/)
- La **Badging API** est supportée depuis iOS/iPadOS 16.4, permettant d'afficher un badge numérique sur l'icône de l'app comme pour une app native. Source : [WebKit blog, ibid.](https://webkit.org/blog/13878/web-push-for-web-apps-on-ios-and-ipados/)

### Limitations et signaux de fragilité relevés

- **Absence de "silent push" / réveil en arrière-plan général** : le Background Sync API n'est pas supporté sur Safari iOS, les WebSockets ne fonctionnent pas app fermée, et il n'existe pas de moyen de vérifier programmatiquement la validité d'un token/abonnement push. Source : synthèse de sources secondaires convergentes (guides techniques, ex. [academy.insiderone.com — Web Push Support for Mobile Safari](https://academy.insiderone.com/docs/web-push-support-for-mobile-safari)) — **pas de confirmation officielle Apple/WebKit trouvée formulant cela explicitement comme une limitation documentée**, à vérifier si une décision d'implémentation en dépend fortement.
- **Retours d'expérience de développeurs sur la fiabilité de la livraison** : plusieurs rapportent des abonnements push qui cessent de fonctionner après une période d'inactivité prolongée de l'app (endpoint devenant inactif après 1 à 2 semaines dans certains témoignages), nécessitant une réinstallation ou un nouvel abonnement. Source : sources secondaires agrégées (forums développeurs, retours d'expérience), notamment le fil [Apple Developer Forums — "Request for Assistance: Safari Web Push Notification Token Expiration Issues"](https://developer.apple.com/forums/thread/786360). **Réserve méthodologique** : ce sont des témoignages, pas une documentation officielle chiffrant un taux de perte ou une durée de validité garantie — à recouper en conditions réelles avant de bâtir une fonctionnalité critique dessus.
- **Permission liée à l'installation** : sur iOS en général (comportement système, pas spécifique au Web Push), une permission de notification refusée ou ignorée n'est **pas re-demandée automatiquement** ; l'utilisateur doit soit changer le réglage manuellement dans les réglages système, soit désinstaller/réinstaller l'app pour repartir sur un état "non déterminé". Source : synthèse de sources secondaires sur le comportement standard iOS ([sarunw.com](https://sarunw.com/posts/how-to-reset-push-notification-permission-on-ios/) et fils de discussion Apple Developer Forums) — comportement générique iOS, pas un article officiel Apple dédié au cas Web Push PWA trouvé précisément dans cette recherche.
- **Épisode EU (iOS 17.4, février-mars 2024)** — contexte historique important à connaître mais **résolu** : en bêta d'iOS 17.4, Apple avait annoncé la suppression des "Home Screen web apps" dans l'UE pour raison de conformité au Digital Markets Act (DMA), ce qui aurait cassé toute PWA installée (donc le Web Push) pour les utilisateurs européens. Après un retour négatif massif, Apple est revenu sur cette décision avant la sortie finale d'iOS 17.4 (1er mars 2024) : les web apps sur écran d'accueil, alimentées par WebKit, ont été maintenues en l'état dans l'UE. Sources : [MacRumors, 15 février 2024](https://www.macrumors.com/2024/02/15/ios-17-4-web-apps-removed-apple/), [9to5Mac, 1er mars 2024](https://9to5mac.com/2024/03/01/apple-home-screen-web-apps-ios-17-eu/), [TechCrunch, 1er mars 2024](https://techcrunch.com/2024/03/01/apple-reverses-decision-about-blocking-web-apps-on-iphones-in-the-eu/). **Constat pour le projet** (club en France, donc UE) : aucune restriction actuelle liée à ça, mais l'épisode montre qu'Apple a par le passé menacé de retirer cette fonctionnalité pour des raisons réglementaires propres à l'UE — un facteur de risque de plateforme à connaître, même s'il ne s'est pas concrétisé.

### Évolution récente : Declarative Web Push (iOS/iPadOS 18.4+, Safari 18.5+)

- Apple/WebKit a introduit le **Declarative Web Push** : un format JSON standardisé qui permet au navigateur d'afficher directement une notification **sans exécuter de JavaScript de service worker obligatoire** (le service worker devient optionnel, utilisable seulement pour modifier le contenu affiché). Disponible sur **iOS/iPadOS 18.4** (web apps sur écran d'accueil) et **macOS via Safari 18.5**. Sources : [WebKit — Meet Declarative Web Push](https://webkit.org/blog/16535/meet-declarative-web-push/), [WebKit Features in Safari 18.4](https://webkit.org/blog/16574/webkit-features-in-safari-18-4/), [WebKit Features in Safari 18.5](https://webkit.org/blog/16923/webkit-features-in-safari-18-5/).
- Avantages mis en avant par WebKit : meilleure efficacité énergétique (pas de réveil JS obligatoire), meilleure confidentialité (contourne les complications liées à l'Intelligent Tracking Prevention qui purge les données d'un site non visité récemment), et simplicité d'implémentation côté développeur. Source : [WebKit — Meet Declarative Web Push](https://webkit.org/blog/16535/meet-declarative-web-push/).
- Le Web Push "classique" (avec service worker JS, disponible depuis 16.4) continue de fonctionner en parallèle — le Declarative Web Push est une option supplémentaire, pas un remplacement forcé. Source : [WebKit — Meet Declarative Web Push](https://webkit.org/blog/16535/meet-declarative-web-push/).

**Constat global iOS** : le support existe et est réel depuis fin 2023 (iOS 16.4), robuste dans son principe (mêmes standards W3C que Chrome/Firefox, infrastructure APNs gratuite et sans compte développeur payant), mais avec des contraintes UX fortes (installation obligatoire à l'écran d'accueil, permission demandée uniquement depuis l'app installée) et des signaux de fragilité pratique rapportés par des développeurs tiers (abonnements qui expirent, pas de silencieux/réveil en tâche de fond général). Amélioration continue de la plateforme (Declarative Web Push 18.4+) qui va dans le bon sens pour la fiabilité/simplicité.

---

## 3. Ce que ça demande côté implémentation

### 3.1 Enregistrement de l'abonnement côté client (Blazor WebAssembly)

- Le template Blazor PWA génère déjà un `service-worker.js` (et une variante `service-worker.published.js`) — il faut l'étendre pour gérer l'événement `push` (afficher la notification via `self.registration.showNotification(...)`) et l'événement `notificationclick` (ouvrir/focus l'app).
- Côté C#/Blazor, il n'existe pas d'API Push directement exposée en .NET : il faut un **JS interop** minimal pour appeler `navigator.serviceWorker.ready`, puis `registration.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: <clé publique VAPID> })`, et remonter l'objet `PushSubscription` (endpoint + clés `p256dh`/`auth`, sérialisées en JSON) vers le code C# via `IJSRuntime`.
- Cet abonnement est **propre à chaque couple appareil + navigateur** (et se réinitialise si l'utilisateur désinstalle/réinstalle la PWA ou vide les données du navigateur) : un même utilisateur avec plusieurs appareils aura plusieurs abonnements à stocker et cibler.
- Référence technique générique du flux : [MDN — Push API](https://developer.mozilla.org/en-US/docs/Web/API/Push_API), [MDN — PushManager.subscribe()](https://developer.mozilla.org/en-US/docs/Web/API/PushManager/subscribe).

### 3.2 Stockage des abonnements côté Supabase

- Il faut une **nouvelle table Postgres** (ex. `push_subscriptions`) avec au minimum : `user_id` (FK vers l'utilisateur Auth), `endpoint` (text, unique), `p256dh` (text), `auth` (text), et des métadonnées utiles (date de création, dernier succès d'envoi, éventuellement user-agent pour debug).
- **RLS (Row Level Security)** nécessaire : un utilisateur ne doit pouvoir insérer/lire/supprimer que ses propres abonnements (`user_id = auth.uid()`), tandis que l'envoi effectif (lecture de tous les abonnements pour cibler les destinataires) se fait via une Edge Function utilisant la clé de service (`service_role`), qui contourne RLS par conception — schéma similaire à d'autres tables déjà présentes dans le projet nécessitant un accès "admin" côté serveur.
- Exemple officiel Supabase de flux équivalent (mais orienté Expo/FCM plutôt que Web Push standard) : table de profils avec token, table de notifications déclenchant l'envoi via **Database Webhook** sur `INSERT` — l'architecture est transposable au Web Push (webhook sur insertion dans une table d'événements → Edge Function qui lit les abonnements concernés → envoie le push). Source : [github.com/supabase/supabase — exemple push-notifications.mdx](https://github.com/supabase/supabase/blob/master/apps/docs/content/guides/functions/examples/push-notifications.mdx) (l'exemple officiel actuel documente Expo Push et FCM, **pas explicitement le Web Push/VAPID standard** — à adapter).

### 3.3 Génération et gestion des clés VAPID

- VAPID (Voluntary Application Server Identification) est normalisé par la **RFC 8292** ; le protocole Web Push sous-jacent (endpoints HTTP appelés par le serveur applicatif) est normalisé par la **RFC 8030**. Sources : [RFC 8292](https://www.rfc-editor.org/rfc/rfc8292.html), [datatracker.ietf.org/doc/html/rfc8030](https://datatracker.ietf.org/doc/html/rfc8030).
- Principe : une paire de clés ECDSA P-256 (publique/privée), générée **une seule fois** pour l'application. La clé publique est distribuée au client (utilisée dans `pushManager.subscribe()`), la clé privée reste **secrète côté serveur** et sert à signer un JWT joint à chaque requête d'envoi, permettant au service push (Google/Mozilla/Apple selon le navigateur de l'utilisateur) d'attribuer les requêtes à une même entité identifiée. Source : [MDN — Push API](https://developer.mozilla.org/en-US/docs/Web/API/Push_API), [RFC 8292](https://www.rfc-editor.org/rfc/rfc8292.html).
- Génération pratique : la bibliothèque `web-push` (npm) expose `webpush.generateVAPIDKeys()` pour générer la paire en une commande. Source : [npmjs.com/package/web-push](https://www.npmjs.com/package/web-push). Une alternative Deno-native existe également (voir 3.4).
- Stockage côté serveur : la clé privée VAPID doit être conservée en tant que **secret Supabase Edge Function** (`supabase secrets set`), jamais committée ni exposée côté client — mécanisme déjà standard pour toute clé secrète Edge Function dans ce projet.

### 3.4 Fonction serveur d'envoi (Supabase Edge Function, Deno)

- Deux options techniques pour envoyer le push depuis Deno :
  1. **`web-push` (npm) via le compat npm de Deno** (`npm:web-push`), l'écosystème NPM étant accessible dans les Edge Functions Supabase via `esm.sh` ou le spécificateur `npm:`. Source : recherche générale sur les Edge Functions Deno + npm (pas de test direct effectué dans cette recherche — **à valider en pratique**, certaines bibliothèques Node avec dépendances natives ne fonctionnent pas telles quelles dans l'environnement Deno Deploy/Edge Runtime de Supabase).
  2. **Bibliothèque Deno-native dédiée**, ex. [`@negrel/webpush`](https://jsr.io/@negrel/webpush) publiée sur JSR, "construite à partir de zéro avec les Web APIs standard" (chiffrement HTTP Encrypted Content-Encoding, protocole RFC 8030/8292 implémenté manuellement) — évite la dépendance à la compatibilité npm. Exemple de code et génération de clés VAPID documentés dans un article de blog de l'auteur. Source : [negrel.dev/blog/deno-web-push-notifications](https://www.negrel.dev/blog/deno-web-push-notifications/).
- Le protocole Web Push implique trois acteurs : le navigateur (agent utilisateur), le **service de push du navigateur** (FCM pour Chrome/Android, Mozilla Autopush pour Firefox, **service Apple Push transparent via WebKit pour Safari**), et le serveur applicatif (l'Edge Function). Le serveur applicatif n'a **jamais besoin de contacter directement FCM/APNs par ses propres identifiants** — c'est le endpoint fourni dans le `PushSubscription` (propre au navigateur de l'utilisateur) qui pointe déjà vers le bon service, authentifié via VAPID uniquement. Source : [negrel.dev/blog, ibid.](https://www.negrel.dev/blog/deno-web-push-notifications/), [MDN — Push API](https://developer.mozilla.org/en-US/docs/Web/API/Push_API).
- Déclenchement envisageable : **Database Webhook** Supabase sur `INSERT` dans une table d'événements de notification (même mécanisme que l'exemple officiel Expo/FCM cité en 3.2), appelant l'Edge Function qui boucle sur les abonnements des destinataires ciblés et envoie un push par abonnement.

**Constat global implémentation** : aucune brique n'est "boîte noire" — tout repose sur des standards ouverts (Push API, RFC 8030/8292) déjà exposés par Supabase (Postgres + RLS + Edge Functions) et le template Blazor PWA existant. C'est un développement raisonnable mais non trivial : JS interop pour l'abonnement, nouvelle table + RLS, gestion des clés VAPID en secret, Edge Function d'envoi, et gestion des abonnements expirés/invalides (nettoyage périodique recommandé, cf. section 2 sur les abonnements qui expirent sur iOS).

---

## 4. Coûts et limites sur les tiers gratuits concernés

### Pas de service d'envoi tiers payant obligatoire pour le Web Push standard

- Le Web Push standard (RFC 8030 + VAPID/RFC 8292) ne nécessite **aucun compte tiers payant obligatoire** : contrairement à l'ancien push natif mobile qui imposait un projet Firebase Cloud Messaging (FCM) pour Android ou un certificat "Website Push" Apple payant pour l'ancien Safari Push Notifications, le flux moderne s'appuie uniquement sur les clés VAPID générées par le développeur lui-même et les endpoints fournis par chaque navigateur.
- **Aucune adhésion au Apple Developer Program (99 $/an) n'est requise** pour le Web Push standard sur iOS 16.4+ (contrairement à l'ancienne API pré-16.4). Source : synthèse convergente de sources secondaires (voir section 2) — réserve méthodologique déjà signalée : pas de page officielle Apple trouvée le formulant explicitement en une phrase, mais cohérent avec le fait que WebKit présente Web Push comme un standard ouvert sans mention de compte développeur dans son article de lancement ([WebKit blog](https://webkit.org/blog/13878/web-push-for-web-apps-on-ios-and-ipados/)).
- Pour Chrome/Android, le service push sous-jacent est FCM, mais **côté serveur applicatif il n'est pas nécessaire de créer un projet Firebase ni d'utiliser le SDK FCM** — le endpoint FCM est déjà encapsulé dans le `PushSubscription` fourni par le navigateur, et VAPID suffit comme mécanisme d'authentification serveur. C'est une différence importante avec les anciennes intégrations "FCM legacy" qui imposaient l'usage direct du SDK/API FCM avec une clé serveur Firebase.

### Limites Supabase Edge Functions (plan Free)

D'après la documentation officielle Supabase ([supabase.com/docs/guides/functions/limits](https://supabase.com/docs/guides/functions/limits) et [supabase.com/docs/guides/functions/pricing](https://supabase.com/docs/guides/functions/pricing)) :

- **Invocations incluses** : 500 000 par mois sur le plan Free, **sans dépassement facturable possible** (le tableau tarifaire officiel indique "-" pour l'over-usage sur Free — au-delà, il faut passer sur un plan payant, pas de facturation à l'usage supplémentaire).
- **Durée d'exécution max ("wall clock time")** : 150 secondes par invocation (délai avant réponse HTTP 504 si dépassé).
- **CPU time max** : 2 secondes de temps CPU réel par requête (n'inclut pas l'attente I/O asynchrone comme les appels réseau vers les services push).
- **Mémoire max** : 256 MB par fonction.
- **Nombre de fonctions** : jusqu'à 100 sur le plan Free ; taille max d'une fonction : 20 MB (déployée via CLI) ou 5 MB (via dashboard).
- **Appels récursifs / rate limit** : de l'ordre de ~5000 requêtes par minute (limite générale mentionnée dans la doc de troubleshooting officielle).

Ces chiffres sont largement suffisants pour le volume d'une petite app associative (~30-125 utilisateurs) : même avec un envoi quotidien à tous les abonnements, on reste plusieurs ordres de grandeur sous les 500 000 invocations mensuelles. Le CPU time de 2s par requête est un point d'attention seulement si l'Edge Function boucle sur un très grand nombre d'abonnements en une seule invocation (peu probable ici) — solution simple si besoin : découper en plusieurs invocations ou traiter les envois en parallèle avec `Promise.all` (l'attente réseau du push lui-même n'est pas comptée dans le CPU time).

### Spécificités Apple (service Apple Push géré en coulisses)

- Le service qui livre effectivement les notifications aux appareils Apple est **le même APNs (Apple Push Notification service) que pour les apps natives**, mais entièrement géré par WebKit côté client — le serveur applicatif n'a pas à s'authentifier directement auprès d'APNs (pas de certificat, pas de clé `.p8` à gérer), c'est WebKit/Safari qui s'en charge en arrière-plan à partir du endpoint fourni dans l'abonnement. Source : [WebKit blog](https://webkit.org/blog/13878/web-push-for-web-apps-on-ios-and-ipados/).
- **Aucune limite ou quota chiffré publiquement documenté** trouvé dans cette recherche concernant un volume maximal de notifications Web Push envoyées via ce mécanisme (contrairement aux limites très précises documentées côté Supabase Edge Functions) — réserve à noter : c'est un point d'incertitude, l'infrastructure Apple sous-jacente n'exposant pas de documentation de quota destinée aux développeurs Web Push (à la différence de l'API APNs native classique qui a ses propres limites de débit documentées pour les apps natives, non vérifiées ici car hors périmètre PWA).

---

## 5. Comparaison avec l'alternative WhatsApp déjà validée (issue #89)

| Critère | Push natif via PWA (Web Push standard) | Message WhatsApp pré-rédigé (copié-collé manuel) |
|---|---|---|
| Coût d'implémentation | Développement non trivial (service worker, table + RLS, VAPID, Edge Function) | Quasi nul (génération de texte, envoi manuel) |
| Fiabilité de livraison | Bonne sur Android/Chrome ; correcte mais avec signaux de fragilité rapportés sur iOS (abonnements expirés, pas de garantie de délivrabilité documentée) | Dépend de WhatsApp (tiers externe), mais mature et largement utilisé par le public visé |
| Portée | Nécessite installation PWA sur iOS (barrière d'usage réelle), fonctionne sans installation sur Android/Chrome | Fonctionne pour quiconque a WhatsApp, sans dépendance à l'installation d'une PWA |
| Automatisation | Peut être déclenché automatiquement (webhook, cron) sans action humaine répétée | Nécessite une action humaine à chaque envoi (copier-coller) |
| Dépendance à un tiers propriétaire fermé | Non : standards ouverts (W3C Push API, RFC 8030/8292), aucun compte tiers payant obligatoire | Oui : dépendance totale à WhatsApp/Meta, hors du contrôle du club |
| Maintenance long terme | Code applicatif à maintenir (gestion des abonnements expirés, compatibilité navigateurs) | Aucune maintenance technique côté club |

---

## Verdict

**Faisable, mais avec des compromis notables — pas un "non réaliste", mais pas un "simplement faisable" non plus.**

- Sur **Android/Chrome**, le Web Push standard est mature, sans installation obligatoire, sans dépendance à un tiers payant, et s'intègre bien à la stack Supabase/Blazor existante. Rien ne s'y oppose techniquement.
- Sur **iOS Safari**, le support est réel depuis fin 2023 (iOS 16.4+) et s'améliore (Declarative Web Push depuis iOS/iPadOS 18.4), sans coût de compte développeur Apple. Mais la contrainte UX est structurante : **l'utilisateur doit explicitement installer la PWA sur son écran d'accueil et accorder la permission depuis l'app installée** — pas depuis un simple onglet Safari. C'est un changement de comportement à obtenir de tous les licenciés utilisant un iPhone, qui ne va pas de soi pour un public non technique. À cela s'ajoutent des signaux (non officiels mais convergents) de fragilité des abonnements sur la durée, et l'absence de garantie de délivrabilité documentée officiellement par Apple pour ce mécanisme.
- Le tier Supabase Free (Edge Functions) est **largement suffisant** en volume pour ce projet (500 000 invocations/mois vs. un usage associatif de quelques dizaines d'utilisateurs) — ce n'est pas un facteur bloquant.
- Le vrai coût n'est pas financier mais en **développement et en maintenance** : JS interop pour l'abonnement, nouvelle table Postgres avec RLS, gestion sécurisée des clés VAPID, Edge Function d'envoi, et surtout gestion des abonnements expirés/invalides côté iOS (nettoyage, ré-abonnement).

### Recommandation actionnable si le projet va de l'avant

1. **Prioriser Android/Chrome** comme cible principale (implémentation plus simple, plus fiable), et traiter iOS comme un support "best effort" avec message clair à l'utilisateur ("installez l'app sur votre écran d'accueil pour recevoir les notifications" — l'app étant déjà PWA installable, ce n'est pas un développement de zéro).
2. Étendre le `service-worker.js` du template Blazor PWA pour gérer `push` et `notificationclick`, avec un petit module JS interop pour `pushManager.subscribe()`.
3. Créer une table `push_subscriptions` avec RLS (chaque utilisateur ne voit/gère que ses propres abonnements), et une Edge Function `service_role` pour l'envoi.
4. Générer une paire de clés VAPID une fois (via `web-push` npm ou une lib Deno native comme `@negrel/webpush`), stocker la clé privée en secret Supabase, exposer la clé publique côté client.
5. Prévoir dès le départ un nettoyage des abonnements invalides (le service push renvoie un code d'erreur — typiquement 404/410 — quand un endpoint n'est plus valide ; supprimer l'abonnement correspondant en base à cette occasion) — important vu les signaux de fragilité rapportés côté iOS.
6. Comparer, une fois un prototype fonctionnel disponible, le taux réel d'adoption/de fiabilité sur le terrain avec l'équipe (~30-125 utilisateurs) avant de décider si ça remplace ou complète l'alternative WhatsApp validée en #89 — rien n'empêche de garder les deux mécanismes en parallèle (push pour qui l'a activé, WhatsApp en filet de sécurité).

---

## Sources principales citées

- https://webkit.org/blog/13878/web-push-for-web-apps-on-ios-and-ipados/
- https://webkit.org/blog/13966/webkit-features-in-safari-16-4/
- https://webkit.org/blog/16535/meet-declarative-web-push/
- https://webkit.org/blog/16574/webkit-features-in-safari-18-4/
- https://webkit.org/blog/16923/webkit-features-in-safari-18-5/
- https://developer.mozilla.org/en-US/docs/Web/API/Push_API
- https://developer.mozilla.org/en-US/docs/Web/API/PushManager/subscribe
- https://web.dev/blog/push-notifications-in-all-modern-browsers
- https://supabase.com/docs/guides/functions/limits
- https://supabase.com/docs/guides/functions/pricing
- https://github.com/supabase/supabase/blob/master/apps/docs/content/guides/functions/examples/push-notifications.mdx
- https://www.rfc-editor.org/rfc/rfc8292.html
- https://datatracker.ietf.org/doc/html/rfc8030
- https://www.npmjs.com/package/web-push
- https://www.negrel.dev/blog/deno-web-push-notifications/
- https://www.macrumors.com/2024/02/15/ios-17-4-web-apps-removed-apple/
- https://9to5mac.com/2024/03/01/apple-home-screen-web-apps-ios-17-eu/
- https://techcrunch.com/2024/03/01/apple-reverses-decision-about-blocking-web-apps-on-iphones-in-the-eu/
- https://developer.apple.com/forums/thread/786360
- https://sarunw.com/posts/how-to-reset-push-notification-permission-on-ios/

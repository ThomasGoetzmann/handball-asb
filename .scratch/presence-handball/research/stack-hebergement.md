# Recherche : stack technique et hébergement pour l'app de présence handball

Date de la recherche : 2026-08-23

## Question traitée

Identifier et comparer des options de stack technique capables de livrer :
- une PWA installable (Android/iOS/desktop),
- avec un backend (authentification par lien magique/invitation, base de données, job de scraping périodique des pages FFHB),

hébergeable **gratuitement ou pour moins de 2€/mois**, à l'échelle visée (~30 utilisateurs en v1, jusqu'à ~125 en dimensionnement prudent), en comparant :
- (a) rester en **C#/.NET** (Blazor WASM PWA + ASP.NET Core API, hébergement Azure/Fly.io/Railway),
- (b) une alternative **web-native cross-platform** (Next.js ou SvelteKit + Supabase/Firebase),
- et éventuellement une troisième option (Cloudflare Workers/D1).

## Méthode et sources consultées

Recherche effectuée via WebSearch/WebFetch contre des sources primaires (documentation officielle), le 2026-08-23. Les tiers gratuits des plateformes cloud changent souvent ; toutes les valeurs ci-dessous sont datées de cette consultation et doivent être revérifiées avant une décision finale ou une mise en production.

Sources principales consultées :
- Microsoft Learn : Blazor PWA, Blazor hosting models, Azure Static Web Apps (plans/quotas), Azure Functions (pricing, timer trigger, consumption costs), Azure App Service (hosting plans)
- WebKit.org (Apple) : Web Push for Web Apps on iOS/iPadOS, Tracking Prevention (ITP / 7-day cap on script-writable storage)
- Fly.io docs (pricing)
- Railway docs (pricing/plans)
- Vercel docs (Hobby plan, cron jobs usage & pricing, limits)
- Cloudflare Workers docs (pricing/limits)
- Supabase docs (pricing, cron, auth passwordless/magic link, rate limits)
- Firebase docs (Cloud Functions quotas/FAQ)
- Next.js docs (PWA guide, manifest)
- SvelteKit docs (service workers)
- GitHub Docs (billing for GitHub Actions)

## Option A — C#/.NET : Blazor WebAssembly PWA + ASP.NET Core API

### Description
Blazor WebAssembly (WASM) fournit un template PWA officiel (`dotnet new blazorwasm --pwa`) générant manifest, service worker et icônes. Le backend serait une API ASP.NET Core (auth par lien magique maison, EF Core + base de données, job planifié pour le scraping FFHB).

### PWA sur iOS
- Le template Blazor PWA est un standard web (manifest + service worker), donc les mêmes règles s'appliquent partout. La doc Microsoft indique explicitement : « On iOS, visitors can install the PWA using Safari's **Share** button and its **Add to Homescreen** option » — pas de bouton d'installation natif comme sur Chrome/Edge, il faut passer par le menu Partager de Safari.
  Source : https://learn.microsoft.com/en-us/aspnet/core/blazor/progressive-web-app/
- Le Web Push pour les web apps ajoutées à l'écran d'accueil est supporté depuis **iOS/iPadOS 16.4**, nécessite que le `display` du manifest soit `standalone` ou `fullscreen`, et que la demande de permission soit déclenchée par une interaction utilisateur explicite (ex. bouton « s'abonner »). Aucune inscription au programme développeur Apple n'est requise.
  Source : https://webkit.org/blog/13878/web-push-for-web-apps-on-ios-and-ipados/
- Limitation transversale (non spécifique à Blazor) : Safari applique un **"7-Day Cap on all script-writable storage"** (ITP) qui purge le stockage local (LocalStorage, IndexedDB, cache) après 7 jours sans interaction utilisateur sur le site — MAIS WebKit prévoit une **exception explicite pour le domaine de premier niveau des web apps ajoutées à l'écran d'accueil**, qui échappe à cette purge.
  Source : https://webkit.org/tracking-prevention/ (voir aussi https://bugs.webkit.org/show_bug.cgi?id=209501)
- Ces contraintes sont générales à toute PWA sous Safari/WebKit et s'appliquent donc identiquement aux options B/C ci-dessous : elles ne pénalisent pas spécifiquement Blazor.

### Coût d'hébergement à l'échelle visée
- **Azure Static Web Apps (Free plan)** : hébergement statique gratuit (0 €), avec API managée via Azure Functions intégrées, 250 Mo max par app, 2 domaines personnalisés, 3 environnements de staging, pas de SLA.
  Source : https://learn.microsoft.com/en-us/azure/static-web-apps/plans
- **Azure App Service Free (F1)**, si une vraie API ASP.NET Core séparée est nécessaire : partage de VM avec d'autres clients, quota de **60 minutes CPU/jour**, pas de scale-out, et l'app peut être suspendue en cas de dépassement de quota même avec "Always On" activé (Always On n'est de toute façon pas disponible sur ce tier).
  Source : https://learn.microsoft.com/en-us/azure/app-service/overview-hosting-plans
- **Azure Functions (Consumption plan)** : grattuit jusqu'à **1 million d'exécutions et 400 000 Go-s de consommation par mois et par abonnement**, largement suffisant pour un job de scraping quotidien.
  Source : https://azure.microsoft.com/en-us/pricing/details/functions/
- **Fly.io** : n'a **plus de tier permanent gratuit en 2026** (le "free allowance" a été supprimé) ; le nouveau compte reçoit un crédit d'essai limité dans le temps. Une petite machine partagée (shared-cpu-1x, 256 Mo) coûte environ **2,02 $/mois**, plus le stockage (0,15 $/Go/mois pour les volumes). Une combinaison app + Postgres minimal dépasse rapidement 2 €/mois.
  Source : https://fly.io/docs/about/pricing/
- **Railway** : Plan Free = **1 $ de crédit gratuit/mois** (insuffisant pour un service always-on) ; Plan Hobby = **5 $/mois** minimum (avec 5 $ d'usage inclus), au-delà facturé à l'usage (RAM/CPU/egress). Dépasse le budget de 2 €/mois visé.
  Source : https://docs.railway.com/pricing/plans

**Verdict coût** : Static Web Apps Free + Azure Functions Consumption (gratuit) est la seule combinaison Azure qui reste sous 2 €/mois pour ce périmètre ; Fly.io et Railway dépassent le budget dès qu'un service always-on est nécessaire (API ASP.NET Core classique hors Functions).

### Job périodique de scraping FFHB
- Sur **Azure Functions Consumption plan**, les timer triggers sont pleinement supportés et gratuits dans la limite du free grant. Attention aux limites d'exécution : **timeout par défaut 5 min, maximum configurable 10 min** sur Consumption plan (`functionTimeout` dans host.json) ; pour un traitement HTTP déclenché, 230 secondes est la limite dure imposée par le load balancer Azure, indépendamment de `functionTimeout`.
  Source : https://learn.microsoft.com/en-us/azure/azure-functions/functions-bindings-timer ; https://learn.microsoft.com/en-us/answers/questions/1168049/how-can-i-increase-the-timeout-for-azure-consumpti (confirmé par doc officielle des limites de host.json)
- Ces limites sont largement suffisantes pour un scraping HTML léger des pages FFHB (quelques secondes à quelques dizaines de secondes).
- Alternative complémentaire : **GitHub Actions** avec un workflow `schedule` (cron), qui reste gratuit et illimité sur dépôt public, ou **2 000 minutes/mois gratuites** sur dépôt privé (compte Free). Peut servir de job de scraping indépendant de l'hébergeur choisi, en écrivant directement en base via une API ou une connexion DB.
  Source : https://docs.github.com/en/billing/managing-billing-for-github-actions/about-billing-for-github-actions

### Auth par lien magique
- Pas de solution "magic link" packagée officiellement dans ASP.NET Core Identity ; il faut l'implémenter soi-même (génération de token à durée de vie limitée, lien signé, envoi par email via un service tiers comme SendGrid/Azure Communication Services, validation côté API). C'est un développement custom mais standard (well-known pattern), documenté dans divers articles/ examples ASP.NET Core Identity externalLogin/token providers — pas de doc "officielle" clé en main équivalente à Supabase.

### Complexité pour un dev C#
- **Nulle à faible** : c'est la stack native du développeur principal. Toute la chaîne (Blazor, ASP.NET Core, EF Core, Azure Functions) est dans l'écosystème .NET connu.

---

## Option B — Next.js + Supabase (ou SvelteKit + Supabase)

### Description
Frontend Next.js (ou SvelteKit) déployé en PWA (manifest + service worker), backend fourni par **Supabase** : base de données Postgres managée, Auth intégrée (dont magic link), Edge Functions, et un scheduler SQL (`pg_cron`) pour le job périodique.

### PWA sur iOS
- Next.js fournit un guide officiel de construction de PWA (manifest, service worker via `navigator.serviceWorker.register`) — mêmes fondations web standards que Blazor, donc **mêmes contraintes iOS** (installation via Partager > Ajouter à l'écran d'accueil, Web Push disponible depuis iOS 16.4, exception ITP pour apps ajoutées à l'écran d'accueil).
  Source : https://nextjs.org/docs/app/guides/progressive-web-apps
- SvelteKit a un support intégré des service workers (fichier `src/service-worker.js` auto-bundlé et enregistré), documenté comme adapté à la construction de PWA.
  Source : https://svelte.dev/docs/kit/service-workers
- Aucune des deux stacks web-natives n'offre d'avantage ou de désavantage particulier sur iOS par rapport à Blazor WASM : les limitations viennent de WebKit/Safari, pas du framework.

### Coût d'hébergement à l'échelle visée
- **Frontend (Next.js sur Vercel Hobby, gratuit)** : plan gratuit mais **restreint à un usage non commercial/personnel** selon les "fair use guidelines" de Vercel — un point d'attention pour une appli de club (à vérifier/accepter, usage probablement toléré pour une asso à but non lucratif mais ce n'est pas garanti contractuellement). Limites Hobby : 1 000 000 invocations de fonctions, 4 CPU-heures actives, durée max de fonction 300 s (5 min), 100 déploiements/jour, 1 000 000 requêtes edge.
  Source : https://vercel.com/docs/plans/hobby
- **SvelteKit** peut être déployé de façon équivalente sur Vercel/Netlify/Cloudflare Pages (mêmes contraintes de plan gratuit selon la plateforme).
- **Supabase (Free plan)** : 500 Mo de base Postgres, **50 000 utilisateurs actifs mensuels (Auth)**, 500 000 invocations Edge Functions incluses, 5 Go d'egress, 1 Go de stockage fichier, limite de **2 projets actifs**, et **pause du projet après 1 semaine d'inactivité** (redémarrage nécessaire, à surveiller pour un usage de club avec activité irrégulière hors saison).
  Source : https://supabase.com/pricing
- Total réaliste : **0 €/mois** pour ~30 à 125 utilisateurs (très en dessous des seuils Auth 50k MAU et proche des seuils Edge Functions/egress, à surveiller si usage image/fichiers lourd).

### Job périodique de scraping FFHB
- **Supabase Cron** (basé sur l'extension Postgres `pg_cron`) permet de programmer des jobs SQL ou des appels HTTP (par ex. invoquer une Edge Function qui fait le scraping) à des fréquences allant de la seconde à l'année, avec une recommandation de ne pas dépasser 8 jobs concurrents et un plafond de **10 minutes d'exécution par job**. La documentation ne précise pas explicitement de restriction par plan, ce qui suggère une disponibilité sur le plan Free (à valider en pratique lors de l'implémentation).
  Source : https://supabase.com/docs/guides/cron
- Alternative : **Vercel Cron Jobs** sur plan Hobby, mais **limités à une exécution par jour** (les expressions plus fréquentes font échouer le déploiement) et sans garantie d'horaire précis (fenêtre de +/- 1h) — suffisant pour un scraping quotidien des calendriers FFHB.
  Source : https://vercel.com/docs/cron-jobs/usage-and-pricing ; https://vercel.com/changelog/cron-jobs-now-support-100-per-project-on-every-plan
- Alternative universelle : **GitHub Actions** (cf. Option A), indépendante de la stack, gratuite (dépôt public) ou 2 000 min/mois (dépôt privé, plan Free).

### Auth par lien magique
- **Supabase Auth** supporte nativement les **"Magic Links"** (passwordless email login), activés par défaut, avec expiration après 1 heure et une limite de une demande par 60 secondes par utilisateur. C'est une solution clé en main, alignée avec le besoin métier "Invitation par lien magique".
  Source : https://supabase.com/docs/guides/auth/auth-email-passwordless
- **Point d'attention important** : le service SMTP intégré gratuit de Supabase est limité à **2 emails/heure** — insuffisant même pour 30 utilisateurs en cas de pic (ex. début de saison). Il faut configurer un SMTP personnalisé (ex. Resend, Brevo/Sendinblue gratuit jusqu'à 300 emails/jour) pour la production, ce qui reste gratuit à cette échelle mais ajoute une étape de configuration.
  Source : https://supabase.com/docs/guides/auth/auth-smtp (limite 2 emails/h) et https://supabase.com/docs/guides/deployment/going-into-prod

### Complexité pour un dev C#
- **Modérée**. Il faut apprendre : un framework frontend JS/TS (React/Next.js ou Svelte/SvelteKit), le modèle serverless/edge (fonctions, cold starts), SQL/Postgres via le client Supabase ou un ORM JS (Prisma/Drizzle), et les Row Level Security policies Postgres pour l'autorisation (concept nouveau si le dev vient d'EF Core + ASP.NET Identity). Contrepartie : Supabase fournit énormément de briques prêtes à l'emploi (auth, DB, cron, API auto-générée) qui réduisent le code à écrire par rapport à une API ASP.NET Core faite main.

---

## Option C (complémentaire) — Cloudflare Workers + D1 (mentionnée pour complétude)

- **Free plan Cloudflare Workers** : 100 000 requêtes/jour, **10 ms de CPU par invocation** (très limité pour un scraping HTML avec parsing DOM), **5 Cron Triggers par compte** (contre 250 en payant). D1 (SQLite) est disponible en free tier avec limites de lecture/écriture journalières.
  Source : https://developers.cloudflare.com/workers/platform/pricing/
- Le plan payant (5 $/mois) lève la limite CPU à 30 millions de ms CPU inclus/mois et autorise jusqu'à 15 minutes de CPU par Cron Trigger — mais cela dépasse le budget de 2 €/mois visé si retenu uniquement pour lever cette contrainte.
- Cette option est **écartée en première intention** : le CPU-time de 10 ms sur le plan gratuit est trop juste pour un scraping HTML (parsing DOM, requêtes réseau) sans optimisation poussée, et elle ajoute une complexité d'appropriation plus grande pour un dev C# (runtime V8 isolates, pas de Node.js complet) sans bénéfice net par rapport à Next.js/SvelteKit + Supabase.

---

## Tableau comparatif de synthèse

| Critère | A. Blazor WASM PWA + ASP.NET Core (Azure SWA Free + Functions Consumption) | B. Next.js/SvelteKit PWA + Supabase (+ Vercel/Netlify Hobby) | C. Cloudflare Workers + D1 (complément) |
|---|---|---|---|
| PWA installable iOS | Oui, via Safari Partager > Ajouter à l'écran d'accueil (standard web) | Oui, identique (standard web) | Identique si utilisé comme backend seul |
| Web Push iOS | Supporté iOS ≥ 16.4, interaction utilisateur requise | Identique | Identique |
| Coût mensuel réaliste (30-125 users) | ~0 € (SWA Free + Functions Consumption dans le free grant) | ~0 € (Vercel/Netlify Hobby + Supabase Free), sous réserve de la clause "non-commercial" Vercel | ~0 € frontend mais CPU 10ms/req trop juste pour scraping |
| Job périodique gratuit | Oui, timer trigger Azure Functions (timeout 5-10 min) ou GitHub Actions | Oui, Supabase Cron (pg_cron, jusqu'à 10 min/job) ou Vercel Cron (1x/jour) ou GitHub Actions | Cron Triggers limités (5/compte, 10ms CPU) sur Free |
| Auth magic link | À développer soi-même (pas de brique officielle clé en main) | Nativement supporté par Supabase Auth (attention limite SMTP intégrée 2 emails/h, prévoir SMTP externe) | Nécessiterait aussi Supabase/Auth0/Clerk en complément |
| Complexité pour dev C# | Très faible (stack native) | Modérée (JS/TS, Postgres RLS, écosystème serverless) | Élevée (runtime V8 isolates, moins de tooling .NET) |
| Fly.io / Railway comme hébergeur d'API | Dépassent 2€/mois dès un service always-on (Fly ~2-4$/mois minimum ; Railway 5$/mois Hobby) | Non applicable (pas de serveur always-on nécessaire) | Non applicable |

## Recommandation finale

**Deux options restent réellement viables sous la contrainte "gratuit ou < 2 €/mois"** à l'échelle visée : l'option A (Blazor WASM + Azure Static Web Apps Free + Azure Functions Consumption) et l'option B (Next.js ou SvelteKit + Supabase Free, hébergé sur Vercel/Netlify Hobby). Fly.io et Railway sont écartés dès qu'un service *always-on* est nécessaire, car ils ont perdu ou n'ont jamais eu de tier gratuit pérenne pour ce cas d'usage (Fly.io ~2 €/mois minimum pour une machine seule, sans compter le stockage Postgres ; Railway 5 $/mois minimum sur le plan Hobby).

**Recommandation : Option A (Blazor WebAssembly PWA + ASP.NET Core API sur Azure Static Web Apps Free + Azure Functions Consumption)**, pour les raisons suivantes :
1. **Coût** : reste à 0 €/mois de façon fiable et documentée dans le free grant officiel Microsoft (1M exécutions Functions/mois, hébergement statique gratuit), sans clause d'usage "non-commercial" comme sur Vercel Hobby.
2. **Complexité d'appropriation nulle** pour le développeur principal (profil C#/.NET) — pas de nouvelle stack ni de nouveau paradigme (Postgres RLS, JS build tooling) à apprendre pour livrer la v1, ce qui réduit le risque calendaire pour un club avec peu de ressources dev.
3. **Job de scraping** : les timer triggers Azure Functions couvrent largement le besoin (scraping HTML léger, 1x/jour), avec une marge confortable dans le free grant.
4. Le principal développement additionnel par rapport à l'option B est l'implémentation manuelle du flux "lien magique" (pas de brique Identity officielle prête à l'emploi) — un coût de développement ponctuel, pas un coût d'hébergement récurrent.

**Risques et limitations identifiés (à surveiller quel que soit le choix) :**
- **PWA iOS** : l'installation reste manuelle (menu Partager de Safari, pas de bannière d'installation automatique comme sur Chrome/Android) — impact UX à anticiper dans l'onboarding des joueurs. Le Web Push iOS nécessite iOS ≥ 16.4 et une interaction utilisateur explicite ; les appareils plus anciens n'auront pas de notifications push (fonctionnalité de toute façon hors scope v1 selon la carte du projet).
- **Stockage local iOS** : la purge ITP à 7 jours ne s'applique pas aux apps ajoutées à l'écran d'accueil, donc le mode offline (cache Blazor/service worker) reste fiable une fois l'app installée — mais reste vulnérable tant que l'utilisateur navigue uniquement via Safari sans "ajouter à l'écran d'accueil".
- **Azure App Service Free (F1)**, si jamais utilisé pour héberger une API classique hors Functions, est limité à 60 minutes CPU/jour et peut suspendre l'app en cas de dépassement — à éviter, préférer Azure Functions (serverless) pour rester dans le free grant sans ce risque.
- **Option B en solution de repli** : si l'équipe préfère malgré tout une stack web-native (par exemple pour bénéficier de l'auth magic link "clé en main" de Supabase), il faut : (a) configurer un SMTP externe dès le départ car la limite native de 2 emails/heure est bloquante même à 30 utilisateurs, (b) vérifier explicitement auprès de Vercel que l'usage associatif/club est toléré sous la clause "non-commercial" du plan Hobby (ou héberger le frontend ailleurs, par ex. Cloudflare Pages/Netlify, dont les conditions gratuites sont à vérifier séparément), et (c) surveiller la pause automatique du projet Supabase après 7 jours d'inactivité (risque réel hors saison de handball).
- Tous les chiffres de tiers gratuits ci-dessus sont **sujets à changement** (cf. l'historique de Fly.io qui a supprimé son tier gratuit en 2024) : à revérifier avant la mise en production finale.

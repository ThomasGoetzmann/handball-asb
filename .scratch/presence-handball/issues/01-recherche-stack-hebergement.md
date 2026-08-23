Type: research
Status: resolved

## Question

Identifier et comparer des options de stack technique capables de livrer une PWA installable (Android/iOS/desktop) avec un backend (authentification par lien magique/invitation, base de données, job de scraping périodique), hébergeables gratuitement ou pour moins de 2€/mois à l'échelle visée (~30 utilisateurs en v1, jusqu'à ~125 en dimensionnement prudent).

Comparer au moins :
- Rester en **C#/.NET** (ex. Blazor WASM en PWA + API ASP.NET Core, hébergement type Azure Static Web Apps/App Service free tier, Fly.io, Railway...).
- Au moins une alternative **web-native cross-platform** mature pour PWA + auth + DB managée (ex. Next.js/SvelteKit + Supabase ou Firebase).

Pour chaque option, documenter avec sources primaires (docs officielles) :
- Capacité PWA réellement installable sur iOS (limitations connues de Safari/WebKit pour les PWA).
- Coût réel d'hébergement à l'échelle visée (tiers gratuits, seuils de dépassement).
- Capacité à exécuter un job périodique (cron/scheduled function) pour le scraping FFHB dans le tier gratuit.
- Support natif ou facile d'un flux d'auth par lien magique (passwordless).
- Complexité d'appropriation pour un développeur C# découvrant la stack (si stack alternative).

## Answer

Détail complet, sources et tableau comparatif : [research/stack-hebergement.md](../research/stack-hebergement.md).

Deux options restent réellement viables sous la contrainte "gratuit ou < 2€/mois" à l'échelle visée (~30-125 utilisateurs) :

- **Option A — Blazor WebAssembly PWA + ASP.NET Core API, hébergée sur Azure Static Web Apps (Free) + Azure Functions (Consumption)** : ~0€/mois de façon fiable (1M exécutions Functions/mois gratuites), aucune montée en compétence pour un dev C#, timer trigger largement suffisant pour le scraping FFHB quotidien. Point faible : pas de brique "lien magique" clé en main dans ASP.NET Core Identity — à développer soi-même (pattern standard, mais du code en plus).
- **Option B — Next.js/SvelteKit + Supabase (Free), frontend sur Vercel/Netlify Hobby** : ~0€/mois, auth par lien magique nativement supportée par Supabase Auth. Points faibles : SMTP intégré Supabase plafonné à 2 emails/heure (SMTP externe requis dès le départ), projet Supabase Free mis en pause après 7 jours d'inactivité (risque réel hors saison), plan Vercel Hobby restreint à un usage non-commercial (statut d'un club amateur à clarifier).
- Fly.io et Railway sont **écartés** : plus de tier gratuit pérenne pour un service always-on (Fly.io ~2$/mois minimum, Railway 5$/mois minimum). Cloudflare Workers écarté aussi (10ms CPU/requête sur le Free plan, trop juste pour du scraping HTML).
- Les limitations PWA sur iOS (installation manuelle via Safari > Partager > Ajouter à l'écran d'accueil ; Web Push disponible seulement depuis iOS 16.4 avec interaction utilisateur) sont **identiques pour toutes les options** — ce sont des contraintes WebKit/Safari, pas des frameworks.

**Recommandation** : Option A (Blazor WASM + Azure), pour le coût nul fiable sans clause d'usage restrictive et l'absence de montée en compétence pour le développeur C# principal — le seul surcoût réel est de coder le flux "lien magique" soi-même.

Tous les chiffres de tiers gratuits sont datés du 2026-08-23 et à revérifier avant mise en production (précédent : suppression du tier gratuit permanent de Fly.io).

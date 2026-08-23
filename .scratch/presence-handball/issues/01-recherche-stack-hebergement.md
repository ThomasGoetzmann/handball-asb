Type: research
Status: claimed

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

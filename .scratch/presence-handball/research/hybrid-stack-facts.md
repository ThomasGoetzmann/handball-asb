# Vérification de faits : client C# Supabase (Blazor WASM) & tier gratuit Azure SQL Database

Date de vérification : **2026-08-23**
Contexte : éclairer la décision de stack de l'issue #3 (`ThomasGoetzmann/handball-asb`). Ce document ne tranche pas le ticket, il ne fait qu'établir deux faits techniques avec sources primaires.

---

## Résumé exécutif

1. **Supabase C# / Blazor WASM : viable, et le projet est en pleine reprise en main.** Le dépôt `supabase-community/supabase-csharp` est devenu un **monorepo activement maintenu** (commits du 2026-08-21, release **v1.6.0 du 2026-08-07**, 6 releases entre juillet et août 2026), avec un **nouveau mainteneur (`Tr00d`) qui annonce publiquement le passage sous support officiel Supabase** (commentaire du 2026-07-03). Auth **Magic Link** (`SendMagicLink`, `SignInWithOtp`, `VerifyOTP`) et **Postgres via PostgREST** sont présents et documentés officiellement. Les packages ciblent **`netstandard2.1`** → compatibles Blazor WebAssembly. **Aucune dépendance serveur-only** dans les paquets livrés : `Npgsql` (TCP direct Postgres) n'apparaît que dans les projets de **tests**, jamais dans un package publié. Le SDK **reconnaît explicitement Blazor** comme framework hôte de première classe (détection `Microsoft.AspNetCore.Components` dans la télémétrie `X-Client-Info`).
   ⚠️ **Un seul point noir, ouvert depuis 2024 : le module Realtime (WebSocket) casse en Blazor WASM.** Contournement documenté et simple : `AutoConnectRealtime = false`.

2. **Azure SQL Database free offer : gratuit à vie, mais avec un quota de calcul qui est le vrai facteur limitant.** **100 000 vCore-secondes de compute serverless + 32 Go de données + 32 Go de sauvegarde, par base et par mois**, **jusqu'à 10 bases par abonnement**, **sans limite de durée** ("free forever"). Le quota **ne se reporte pas** d'un mois sur l'autre. La **région est verrouillée** au niveau de l'abonnement dès la première base gratuite créée. Compatible EF Core depuis une Azure Function Consumption **sans blocage technique**, mais l'auto-pause serverless impose une **logique de retry obligatoire** (erreur `40613` sur la première connexion après pause, reprise « généralement en moins d'une minute »). **Pas de SLA** — Microsoft recommande cet offre pour du dev / PoC.

---

## 1. Client C#/.NET pour Supabase — état au 2026-08-23

### 1.1 Le dépôt est-il maintenu et à jour ? **Oui, très activement.**

Données brutes de l'API GitHub (`gh api repos/supabase-community/supabase-csharp`) :

| Fait | Valeur |
| --- | --- |
| Dépôt | `supabase-community/supabase-csharp` — « A C# Client library for Supabase » |
| Archivé ? | **non** (`archived: false`) |
| Dernier push | **2026-08-21T13:56:36Z** |
| Dernière release | **v1.6.0 — 2026-08-07T05:48:09Z** |
| Releases précédentes | v1.5.0 (2026-07-30), v1.4.0 (2026-07-23), v1.3.0 (2026-07-20), v1.2.0 (2026-07-16), v1.1.2 (2025-09-30) |
| Stars / issues ouvertes | 695 / 89 |
| Branche par défaut | `master` |

Le trou entre **v1.1.2 (2025-09-30)** et **v1.2.0 (2026-07-16)** correspond à une période d'inactivité, explicitement reconnue par le nouveau mainteneur :

> « I'm the new maintainer of the Supabase C# SDK. Sadly, the repo has been inactive for quite some time, but it's moving under **official support from Supabase**. » — `Tr00d`, 2026-07-03, [issue #324](https://github.com/supabase-community/supabase-csharp/issues/324#issuecomment)

Depuis juillet 2026, la cadence est soutenue : 5 releases en 3 semaines, mise en place d'un *quality gate* CI, de `dependabot`, d'un fichier `sdk-compliance.yaml` (matrice de parité avec `supabase-js`), de *trusted publishing* NuGet, et de guides de migration. Les commits du 2026-08-21 incluent des évolutions fonctionnelles (`feat(postgrest): add injectable HttpClient support`, `feat(postgrest): add opt-in retry option`).

**Le dépôt est désormais un monorepo** — les anciens dépôts séparés (`gotrue-csharp`, `postgrest-csharp`, `realtime-csharp`, `storage-csharp`, `functions-csharp`) ont été fusionnés sous `packages/` :

```
packages/{Core, Functions, Gotrue, Postgrest, Realtime, Storage, Supabase}
```

**Package NuGet** : `Supabase` (l'ancien id `supabase-csharp` est déprécié). Dernières versions publiées sur nuget.org :

| Version | Publiée le |
| --- | --- |
| **1.6.0** | 2026-08-07 |
| 1.5.0 | 2026-07-30 |
| 1.4.0 | 2026-07-23 |
| 1.3.0 | 2026-07-20 |
| 1.2.0 | 2026-07-16 |

### 1.2 Version .NET ciblée : `netstandard2.1`

`Directory.Build.props` (source primaire, racine du dépôt) :

```xml
<!-- Target frameworks are uniform across the monorepo: shipped packages ship as
     netstandard2.1, and test projects run on net10.0. -->
<PropertyGroup Condition="!$(MSBuildProjectName.EndsWith('.Tests'))">
  <TargetFramework>netstandard2.1</TargetFramework>
</PropertyGroup>
<PropertyGroup Condition="$(MSBuildProjectName.EndsWith('.Tests'))">
  <TargetFramework>net10.0</TargetFramework>
</PropertyGroup>
```

Le README confirme : « .NET Standard 2.1, so it runs on .NET Core 3.0+ / .NET 5+, recent MAUI, Xamarin, and Unity. »

**→ `netstandard2.1` est consommable sans réserve depuis un projet Blazor WebAssembly (`net8.0`/`net9.0`/`net10.0`).** `LangVersion` = `latest`.

### 1.3 Magic Link (authentification passwordless) : **supporté**

API publique dans `packages/Gotrue/Gotrue/Interfaces/IGotrueClient.cs` :

```csharp
// Envoi du lien magique
Task<bool> SendMagicLink(string email, SignInOptions? options = null);

// Variante moderne (parité supabase-js signInWithOtp)
Task<PasswordlessSignInState> SignInWithOtp(SignInWithPasswordlessEmailOptions options);
Task<PasswordlessSignInState> SignInWithOtp(SignInWithPasswordlessPhoneOptions options);

// Vérification du token (OTP à 6 chiffres OU token du lien magique)
Task<TSession?> VerifyOTP(string email, string token, EmailOtpType type = EmailOtpType.MagicLink);
```

Commentaire XML dans le code source :

> « Log in a user using magiclink or a one-time password (OTP). If the `{{ .ConfirmationURL }}` variable is specified in the email template, a magiclink will be sent. If the `{{ .Token }}` variable is specified in the email template, an OTP will be sent. »

Le dépôt contient des tests dédiés (`PasswordlessSignInTests.cs`, `PasswordlessApprovalTests.cs`, `OtpVerificationApprovalTests.cs`, `GenerateLinkTests.cs`).

**Documentation officielle Supabase pour C#** ([supabase.com/docs/reference/csharp/auth-signinwithotp](https://supabase.com/docs/reference/csharp/auth-signinwithotp)) :

```csharp
var options = new SignInOptions { RedirectTo = "http://myredirect.example" };
var didSendMagicLink = await supabase.Auth.SendMagicLink("joseph@supabase.io", options);
```

⚠️ L'URL de destination du lien magique dépend du `SITE_URL` configuré dans le projet Supabase, et l'URL de redirection doit être déclarée dans la liste des redirect URLs autorisées côté Supabase. Le support `redirect_url` sur le Magic Link est présent depuis gotrue-csharp 2.3.5 (janvier 2022).

### 1.4 Requêtes Postgres via PostgREST : **supporté, et 100 % HTTP**

Le package `Postgrest` fournit le query builder typé (`supabase.From<Model>().Select(...).Where(...)`). Point crucial pour WASM :

- **`Npgsql` n'apparaît que dans 3 fichiers du dépôt** : `Directory.Packages.props` (déclaration centralisée des versions), `packages/Postgrest/Postgrest.Tests/Postgrest.Tests.csproj` et `packages/Postgrest/Postgrest.Tests/Support/DatabaseFixture.cs`. **Aucun package publié ne référence Npgsql** → pas de socket TCP direct vers Postgres, donc **pas de blocage navigateur**.
- Tout passe par `HttpClient` (donc, sous WASM, par l'API `fetch` du navigateur via `BrowserHttpHandler`).
- Nouveauté du 2026-08-21 : `feat(postgrest): add injectable HttpClient support` (PR #376) — utile en Blazor WASM pour injecter le `HttpClient` géré par le DI d'ASP.NET Core.

### 1.5 Compatibilité Blazor WebAssembly

**Signaux positifs (sources primaires) :**

- Le SDK **détecte Blazor comme framework hôte de première classe** — `packages/Core/Core/Util.cs` :
  ```csharp
  // Priority is explicit: MAUI wins over Blazor in hybrid apps where both assemblies are present.
  if (assemblies.TryGetValue("Microsoft.Maui", out var maui)) ...
  if (assemblies.ContainsKey("UnityEngine.CoreModule")) ...
  if (assemblies.TryGetValue("Microsoft.AspNetCore.Components", out var blazor))
      return new MetadataEntry("framework", "blazor", GetInformationalVersion(blazor));
  ```
  Blazor est donc une cible reconnue et remontée dans l'en-tête `X-Client-Info`.
- Le client WebSocket a été changé historiquement **précisément pour supporter Blazor WASM** — CHANGELOG, version 0.3.2 (2022-02-18) :
  > « Exchange existing websocket client: WebSocketSharp for **Marfusios/websocket-client** which adds support for **Blazor WASM apps**. »
- Projets communautaires actifs en 2026 combinant Blazor WASM + Supabase C# : `AtanasAngelovCSharp/sedmica-meal-planner` (push 2026-08-07), `darkNapis/BudgetFlowAI` (2026-07-26), `Bora0Dev/MerchantsRoad.Web` (2026-05-21), `rodrigotobarc-ui/limpiohogar-agenda` (2026-03-28).

**⚠️ Avertissement n°1 — Realtime (WebSocket) cassé en Blazor WASM. Issue OUVERTE.**

[Issue #324](https://github.com/supabase-community/supabase-csharp/issues/324) — « Failed to start Websocket client, error: 'Operation is not supported on this platform.' » — ouverte le **2024-08-12**, toujours **ouverte** au 2026-08-23 (dernière activité 2026-08-07).

Cause racine identifiée par le rapporteur : `RealtimeSocket.cs` appelle
```csharp
socket.Options.SetRequestHeader(header.Key, header.Value);
```
méthode annotée `[UnsupportedOSPlatform("browser")]` dans .NET. **Un navigateur ne permet pas de fixer des en-têtes HTTP arbitraires sur un handshake WebSocket** — c'est une limitation de la plateforme web, pas un bug de Supabase. Régression introduite en Supabase **v1.1.1** (la v1.1.0 fonctionnait). Reproduit sur Blazor WASM / .NET 8, confirmé par 3 utilisateurs distincts.

> **Contournement officiel du fil de discussion** (MoienTajik, 2024-10-05) : « The only workaround for now is to mark **`AutoConnectRealtime` as `false`**, if you don't really need it. »

Le mainteneur a pris acte le 2026-07-03 mais **aucun correctif n'est encore livré** dans les releases 1.2.0 → 1.6.0. Une piste technique est citée dans le fil : le client SignalR de .NET (`WebSocketsTransport.cs`) fonctionne bien en Blazor WASM.

**Conséquence pratique** : Auth + PostgREST + Storage + Edge Functions fonctionnent en Blazor WASM ; **Realtime (souscriptions live `postgres_changes`) est indisponible** tant que #324 n'est pas résolu. `Websocket.Client` n'est référencé que par `packages/Realtime/Realtime.csproj` — le reste du SDK n'est donc pas impacté.

**⚠️ Avertissement n°2 — persistance de session : à implémenter soi-même.**

En Blazor WASM il n'y a pas de système de fichiers : il faut fournir une implémentation de `IGotrueSessionPersistence` (option `SessionHandler`) branchée sur le `localStorage`/`sessionStorage` via JS interop, et charger la session au démarrage. C'est le sujet de l'[issue #118](https://github.com/supabase-community/supabase-csharp/issues/118) (« Unable to persist session using blazor wasm », **fermée / résolue**). Référence de code citée par le mainteneur historique `acupofjose` : [`supasharp-todo/SupasharpTodo.Shared/Providers/SupabaseAuthenticationStateProvider.cs`](https://github.com/acupofjose/supasharp-todo/blob/master/SupasharpTodo.Shared/Providers/SupabaseAuthenticationStateProvider.cs) (dépôt Blazor/MAUI, dernier push 2023-09-16 — utile comme modèle, pas comme dépendance).

**⚠️ Avertissement n°3 — CORS.**

Aucun bloqueur identifié : l'API Supabase est explicitement conçue pour l'appel direct depuis le navigateur. Documentation officielle ([supabase.com/docs/guides/api](https://supabase.com/docs/guides/api)) : les APIs « can be used **directly from the browser** (two-tier architecture), or as a complement to your own API server (three-tier architecture) ». La documentation ne détaille pas la configuration CORS exacte, mais c'est le mode d'emploi nominal de `supabase-js`, qui est un client navigateur. À valider par un test réel au premier spike.

**⚠️ Avertissement n°4 — sécurité.** En Blazor WASM, la clé `anon` est publique par construction : **la sécurité repose entièrement sur les Row Level Security (RLS) policies Postgres**. Ce n'est pas une limite du client C#, mais une contrainte d'architecture à intégrer dès la conception du schéma.

### 1.6 Verdict fait n°1

**Oui, un client C#/.NET Supabase maintenu et à jour existe, et il est viable pour Blazor WebAssembly** — sous réserve d'accepter que le **temps réel soit désactivé** (`AutoConnectRealtime = false`) et d'écrire soi-même une **persistance de session sur `localStorage`**. Le risque « projet abandonné », qui était réel jusqu'à mi-2026, s'est nettement réduit : nouveau mainteneur, cadence de release hebdomadaire, et passage annoncé sous support officiel Supabase.

---

## 2. Azure SQL Database — Free offer (2026)

Source primaire : [Try Azure SQL Database for Free](https://learn.microsoft.com/en-us/azure/azure-sql/database/free-offer) (`ms.date: 2026-03-10`, `updated_at: 2026-08-18`) et la [FAQ](https://learn.microsoft.com/en-us/azure/azure-sql/database/free-offer-faq) (`updated_at: 2026-05-15`).

### 2.1 Modalités exactes

| Paramètre | Valeur |
| --- | --- |
| **Quota de calcul** | **100 000 vCore-secondes / mois, par base** (compute serverless) |
| **Stockage de données** | **32 Go max par base** |
| **Stockage de sauvegarde** | **32 Go, gratuit** |
| **Nombre de bases gratuites** | **jusqu'à 10 bases General Purpose par abonnement Azure** |
| **Durée** | **Illimitée** — « The database is **free forever**, with monthly limits. There's **no time limit**. » |
| **Report du quota** | **Aucun** — « No, vCore seconds for each free offer database reset at the start of each calendar month. » |
| **Niveau de service** | General Purpose, **compute serverless**, matériel Standard-series (Gen5) |
| **Plafond de calcul** | **max 4 vCores** (en mode auto-pause) |
| **Éligibilité** | Tout type d'abonnement — « this new offer is available **regardless of your Azure subscription type** » (contrairement à l'ancienne offre qui exigeait un abonnement Azure Free) |
| **SLA** | **Aucun** — « the free amount doesn't come with a service level agreement (SLA) and is **recommended primarily for development and proof-of-concept scenarios** » |

Citation clé (page principale) :

> « For each database, you get **100,000 vCore seconds, 32 GB of data, and 32 GB of backup storage free per month for the lifetime of your subscription**. Each Azure subscription allows you to create **up to 10 General Purpose databases**. »

### 2.2 Comportement au dépassement du quota

Deux options, réglables via **« Behavior when free limit reached »** :

1. **`Auto-pause the database until next month`** (défaut) — la base devient **inaccessible** jusqu'au 1er du mois suivant. Limitations associées :
   - max **4 vCores**, max **32 Go**
   - pas de rétention longue durée (LTR) ; PITR limité à **7 jours**
   - sauvegardes en **LRS uniquement**, gratuites
2. **`Continue using database for additional charges`** — la base reste en ligne, la conso au-delà du quota est facturée au **tarif standard General Purpose serverless**. ⚠️ **Choix irréversible** : « You **can't revert** to the *Auto-pause the database until next month* option. »

Le quota se réinitialise au début de chaque mois calendaire dans les deux cas.

### 2.3 Limitations à connaître (page « Offer limitations »)

- **⚠️ Verrouillage de région** : « once a region is selected for a free database under a subscription, **the same region applies to all free databases in that subscription, and cannot be changed** ».
- Impossible de **restaurer / convertir** une base existante en base free offer.
- **Elastic Jobs** et **DNS Alias** indisponibles.
- Ne peut appartenir ni à un **elastic pool** ni à un **failover group**.
- **Data Sync** indisponible.
- Incompatible avec l'offre **Microsoft Azure for Students Starter**.
- Suppression d'une base free : « it takes **up to one hour** for the slot to become available ».
- Conversion vers un tier payant = **irréversible** : « Once you convert a free offer database to a paid service tier, you can't revert to the free offer. »

### 2.4 Compatibilité EF Core depuis une Azure Function (Consumption plan)

**Aucun blocage technique.** L'offre gratuite est « the same fully managed platform as a service (PaaS) database » — c'est un Azure SQL standard, accessible via TDS/`Microsoft.Data.SqlClient`, donc via EF Core (`UseSqlServer`). Points d'attention documentés :

**a) Retry obligatoire à cause de l'auto-pause** — [Serverless auto-pause and auto-resume](https://learn.microsoft.com/en-us/azure/azure-sql/database/serverless-tier-auto-pause-resume) :

> « If a serverless database is paused, **the first connection attempt resumes the database and returns an error stating that the database is unavailable with error code 40613**. Once the database resumes, retry the connection. **Databases generally resume in less than one minute**. »

> « The latency is generally on the order of **one minute to auto-resume** and **1-10 minutes to auto-pause**. The latency for either operation can be as low as the order of one second. »

> « Retry logic for serverless databases is especially important because temporary connectivity errors due to auto-resume are **predictable**. »

→ Concrètement, en EF Core : activer la résilience de connexion intégrée
`options.UseSqlServer(cs, o => o.EnableRetryOnFailure())`
(Microsoft renvoie explicitement vers « Connection retry logic in SQL Database using Entity Framework Core »).
**Impact produit** : une requête arrivant sur une base en pause peut prendre **~1 minute** — à cumuler avec le cold start de l'Azure Function Consumption. Pour une PWA de présence handball avec un usage sporadique, la base **sera très souvent en pause**.

**b) Réglage de l'auto-pause delay** — [Serverless compute tier overview](https://learn.microsoft.com/en-us/azure/azure-sql/database/serverless-tier-overview) : minimum **15 minutes**, maximum **10 080 minutes (7 jours)**, **défaut 60 minutes**, `-1` pour désactiver. Attention : **désactiver l'auto-pause fait brûler les 100 000 vCore-secondes très vite**. Ordre de grandeur : à 0,5 vCore minimum en continu, 100 000 vCore-s ≈ **200 000 s ≈ 55 h de compute actif par mois** — soit largement moins qu'un mois complet (~730 h) sans pause. **L'auto-pause n'est donc pas optionnelle sur le tier gratuit.**

**c) Connexions depuis Functions Consumption** — [Configure connections to remote services in Azure Functions](https://learn.microsoft.com/en-us/azure/azure-functions/manage-connections) :

> « In the legacy Consumption plan, function apps run in a sandbox environment that limits the number of outbound connections to **600 active (1,200 total) per instance**. When you reach this limit, the Functions host writes the following message to the logs: `Host thresholds exceeded: Connections`. » (Note : le **Flex Consumption plan** n'impose pas ces limites.)

> « Your function code can use the .NET Framework Data Provider for SQL Server (SqlClient)… This provider is also the underlying provider for data frameworks that rely on ADO.NET, such as Entity Framework. Unlike HttpClient and DocumentClient connections, **ADO.NET implements connection pooling by default**. But because you can still run out of connections, you should optimize connections to the database. »

> « Some data frameworks, such as Entity Framework, typically get connection strings from the **ConnectionStrings** section of a configuration file. In this case, you must **explicitly add SQL database connection strings to the *Connection strings* collection of your function app settings** and in the `local.settings.json` file. »

→ En modèle *isolated worker* (.NET 8+), le `DbContext` s'enregistre normalement dans le DI du `Program.cs` ; la chaîne de connexion doit être placée dans la section **Connection strings** de la Function App (pas seulement dans les App settings).

**d) Attention aux features qui empêchent l'auto-pause** (et donc consomment le quota) : géo-réplication, failover groups, LTR, **DNS alias sur le serveur logique**, base de sync SQL Data Sync. Note : plusieurs de ces features sont de toute façon interdites sur le free offer. Le plus courant en pratique : **une session ouverte laissée traîner** (outil de requêtage, Object Explorer SSMS) — « The presence of open sessions… is the most common reason for a serverless database to not auto-pause as expected. »

### 2.5 Verdict fait n°2

Tier gratuit **permanent**, généreux en stockage (**32 Go**), mais dont le facteur limitant est le **compute : 100 000 vCore-secondes/mois non reportables**, ce qui **impose de laisser l'auto-pause active**. EF Core depuis une Azure Function Consumption fonctionne, à condition d'activer `EnableRetryOnFailure()` et d'accepter une **latence de reprise de l'ordre de la minute** sur la première requête après une période d'inactivité. Pas de SLA : Microsoft positionne l'offre pour du **dev / PoC**.

---

## Sources

**Fait n°1 — Supabase C#**
- [github.com/supabase-community/supabase-csharp](https://github.com/supabase-community/supabase-csharp) — README, `Directory.Build.props`, `Directory.Packages.props`, `CHANGELOG.md`, `packages/Core/Core/Util.cs`, `packages/Gotrue/Gotrue/Interfaces/IGotrueClient.cs` (consultés via l'API GitHub le 2026-08-23)
- [Releases — supabase-csharp](https://github.com/supabase-community/supabase-csharp/releases) (v1.6.0, 2026-08-07)
- [Issue #324 — Failed to start Websocket client (Blazor WASM)](https://github.com/supabase-community/supabase-csharp/issues/324) — ouverte
- [Issue #118 — Unable to persist session using blazor wasm](https://github.com/supabase-community/supabase-csharp/issues/118) — fermée
- [NuGet — package `Supabase`](https://www.nuget.org/packages/Supabase) (API nuget.org : 1.6.0 publiée le 2026-08-07)
- [Supabase Docs — C# reference : `signInWithOtp` / Magic Link](https://supabase.com/docs/reference/csharp/auth-signinwithotp)
- [Supabase Docs — Serverless APIs (usage direct navigateur)](https://supabase.com/docs/guides/api)
- [acupofjose/supasharp-todo — exemple Blazor `SupabaseAuthenticationStateProvider`](https://github.com/acupofjose/supasharp-todo)

**Fait n°2 — Azure SQL Database free offer**
- [Try Azure SQL Database for Free](https://learn.microsoft.com/en-us/azure/azure-sql/database/free-offer) — MS Learn, `ms.date` 2026-03-10, mis à jour 2026-08-18
- [Azure SQL Database free offer FAQ](https://learn.microsoft.com/en-us/azure/azure-sql/database/free-offer-faq) — MS Learn, mis à jour 2026-05-15
- [Serverless compute tier — Azure SQL Database](https://learn.microsoft.com/en-us/azure/azure-sql/database/serverless-tier-overview) — MS Learn, `ms.date` 2026-07-28
- [Serverless auto-pause and auto-resume](https://learn.microsoft.com/en-us/azure/azure-sql/database/serverless-tier-auto-pause-resume) — MS Learn, `ms.date` 2026-07-28
- [Configure connections to remote services in Azure Functions](https://learn.microsoft.com/en-us/azure/azure-functions/manage-connections) — MS Learn, `ms.date` 2026-07-07

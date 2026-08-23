# Recherche : faisabilité du scraping FFHB (SM1 / SM2 Betschdorf)

Date : 2026-08-23

Pages étudiées :
- SM1 : https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-02-2e-division-territoriale-masculins-32548/
- SM2 : https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-04-4e-division-territoriale-masculins-32568/

## Résumé exécutif

La page est **scrapable simplement, sans navigateur headless** : les données de match (adversaire, date, heure, identifiants) sont présentes dans un objet JSON intégré directement dans le HTML brut renvoyé par le serveur (attribut `attributes` d'un élément `<smartfire-component name="competitions---rencontre-list">`), pas injectées après coup par une requête JS asynchrone séparée. Un simple `GET` HTTP + extraction regex/parse HTML + `JSON.parse` suffit. Le `robots.txt` autorise explicitement tout crawl (`Disallow:` vide), mais les **CGU du site interdisent, en toutes lettres, "toute reproduction de tout ou partie du contenu du Site... pour un usage privé, collectif ou professionnel"** — une lecture stricte couvre donc le stockage/la republication des données extraites, même pour un usage interne de club ; le risque pratique reste faible (usage non commercial, volumétrie infime, club affilié), mais ce n'est pas formellement autorisé. Aucune API publique/officielle FFHB documentée n'a été trouvée pour se substituer au scraping — seuls des projets tiers non officiels (ex. reverse engineering communautaire sur GitHub, API-Sports payante tierce) existent. La **clé d'identité stable** recommandée pour un match est le champ `ext_rencontreId` de l'objet JSON embarqué (identifiant FFHB de la rencontre, stable à travers les scrapes, distinct de la date/heure qui elle peut être modifiée en cas de report). Un re-scrape **quotidien** (ou bi-quotidien en période de match proche, ex. J-2) est largement suffisant, les changements de calendrier (reports, changements d'horaire) dans les championnats amateurs départementaux étant peu fréquents et jamais annoncés en temps réel minute par minute.

## 1. Structure HTML/DOM et rendu JS

Le site est un WordPress utilisant un moteur de blocs maison ("smartfire-wordpress-block-engine" / "smartfire-blocks-project-library", basé sur React 18 mais avec **rendu côté serveur (SSR) des données**). La page est découpée en une série de web components personnalisés :

```html
<div id="page" class="site smartfire-page-renderer">
  <smartfire-component name="header" attributes="{...}">...</smartfire-component>
  <smartfire-component name="page-header" attributes="{...}">...</smartfire-component>
  <smartfire-component name="competitions---poule-top-menu" ...>
  <smartfire-component name="competitions---poule-selector" ...>
  <smartfire-component name="competitions---journee-selector" ...>
  <smartfire-component name="competitions---rencontre-list" attributes="{ ...JSON... }">
  <smartfire-component name="competitions---mini-classement-or-ads" ...>
  ...
</div>
```

Le composant `competitions---rencontre-list` porte, dans son attribut HTML `attributes` (JSON HTML-encodé, ex. `&quot;`), **l'intégralité des données de la journée affichée**, extraites par un simple `curl` sans exécution JS :

```json
{
  "ext_saison_id": "22",
  "url_competition_type": "departemental",
  "url_competition": "67-02-2e-division-territoriale-masculins-32548",
  "ext_poule_id": "191123",
  "poule": {
    "id": "239395",
    "ext_pouleId": "191123",
    "libelle": "D2TM67 PLE A",
    "journees": [ {"journee_numero":1,"date_debut":"2026-09-11","date_fin":"2026-09-13"}, "...(22 journées pour la saison)..." ],
    "dateDernierUpdateEnfants": "2026-08-22 23:04:30.000"
  },
  "selected_numero_journee": "1",
  "rencontres": [
    {
      "id": "2879477",
      "ext_rencontreId": "2659019",
      "pouleId": "239395",
      "equipe1Id": "...", "equipe2Id": "...",
      "equipe1Score": null, "equipe2Score": null,
      "date": "2026-09-12T20:00:00+02:00",
      "equipementId": "5517",
      "equipe1Libelle": "VOSGES DU NORD SM1",
      "equipe2Libelle": "BETSCHDORF SM1",
      "journeeNumero": "1",
      "rematchDispo": "0"
    }
    // ... 4 autres rencontres de la journée 1 pour cette poule
  ]
}
```

Confirmé par extraction réelle (`curl` + parsing Python) sur les deux poules :
- SM1 (poule `191123`, "D2TM67 PLE A") — Betschdorf SM1 apparaît en journée 1 : `VOSGES DU NORD SM1 vs BETSCHDORF SM1`, `2026-09-12T20:00:00+02:00`, `id=2879477`, `ext_rencontreId=2659019`.
- SM2 (poule `191193`, "D4TM67 PLE A") — Betschdorf SM2 apparaît en journée 1 : `VOSGES DU NORD SM2 vs BETSCHDORF SM2`, `2026-09-12T18:00:00+02:00`, `id=2879959`, `ext_rencontreId=2659547`.

**Pas de SPA au sens strict pour l'accès aux données** : le premier chargement de chaque URL de journée renvoie déjà le HTML complet avec les données embarquées ; React ne fait qu'hydrater l'UI interactive (sélecteurs, filtres) côté client, il ne va pas chercher les données en différé pour l'affichage initial. Le rendu HTML brut (`curl` sans JS) est donc suffisant — vérifié en comparant systématiquement le contenu retourné par `curl` (sans moteur JS) au contenu attendu, qui contient bien les rencontres.

**Pagination par journée** : par défaut, l'URL de la compétition n'affiche que la journée courante (`selected_numero_journee` = la plus proche de la date du jour). Pour parcourir toutes les journées (donc tous les matchs à venir sur la saison), il faut appeler une URL par journée, sur le pattern (vérifié par fetch réel, HTTP 200, JSON `selected_numero_journee` mis à jour en conséquence) :

```
https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/{url_competition}/poule-{ext_pouleId}/journee-{N}/
```

Exemple vérifié : `.../67-02-2e-division-territoriale-masculins-32548/poule-191123/journee-4/` renvoie bien les 5 rencontres de la journée 4, dont certaines avec `"date": null` (match dont l'horaire n'est pas encore fixé — cas à gérer explicitement, ne pas planter le parsing sur une date nulle).

La liste des journées (numéro + dates de début/fin de week-end) est elle-même disponible dans `poule.journees` dès le premier fetch — pas besoin de la deviner, on peut boucler dessus (22 journées pour SM1 sur la saison 2026-2027).

Aucun endpoint API JSON séparé identifiable dans les bundles JS chargés (`main.7f7e3e19.js`, `frontend.js`) — aucune URL `fetch()`/`/wp-json/` pointant vers une API de données de match n'a été trouvée en clair dans ces fichiers (bundle assez petit, ~50 Ko et ~1 Ko). Cela confirme que le flux normal de navigation entre journées passe par un rechargement de page HTML (SSR complet à chaque `journee-N/`), pas par un appel AJAX vers une API dédiée — ce qui, pour du scraping, est en fait plus simple (pas besoin de reverse-engineer un contrat d'API non documenté).

## 2. robots.txt, CGU, API officielle alternative

**robots.txt** (fetch réel, `https://www.ffhandball.fr/robots.txt`, HTTP 200) :

```
# START YOAST BLOCK
# ---------------------------
User-agent: *
Disallow:

Sitemap: https://www.ffhandball.fr/sitemap_index.xml
# ---------------------------
# END YOAST BLOCK
```

Généré par le plugin Yoast SEO, `Disallow:` vide → **aucune restriction technique de crawl**, tout le site est explicitement autorisé aux robots (y compris les pages de compétition).

**CGU** (fetch réel, `https://www.ffhandball.fr/conditions-generales-dutilisation/`) — contiennent, elles, une restriction contractuelle explicite sur la réutilisation du contenu :

> « toute reproduction de tout ou partie du contenu du Site sur un quelconque support pour un usage privé, collectif ou professionnel, est prohibée »

> « aucun Internaute ne doit en aucune manière, reproduire, copier, vendre, revendre ou exploiter dans un but commercial ou à d'autres fins quelles qu'elles soient tout ou partie du Site »

> « le contenu du Site appartient à la FFHANDBALL et se trouve protégé par la législation en vigueur sur les droits d'auteurs »

Aucune mention explicite du mot "scraping", "robot" ou "crawler" dans les CGU, mais l'interdiction de reproduction est formulée de façon large et couvre à la lettre le fait d'extraire et de stocker les données de calendrier, même pour un usage non commercial en interne d'un club.

**Mentions légales** (`https://www.ffhandball.fr/mentions-legales/`) : ne contiennent aucune clause supplémentaire sur le scraping ; se limitent à l'identification de l'éditeur/hébergeur.

**Analyse du risque** : contradiction entre un `robots.txt` permissif (signal technique standard, orienté SEO) et des CGU restrictives (contrat d'utilisation, orienté anti-republication commerciale). Dans la pratique, pour un club affilié qui scrape le calendrier de ses propres équipes, à faible fréquence, pour un usage non commercial et non republié publiquement (usage interne à l'app de présence du club), le risque juridique réel est faible — mais ce n'est **pas formellement couvert par une autorisation explicite**. Recommandation : usage raisonnable (fréquence faible, User-Agent identifiable, pas de republication publique du contenu FFHB brut au-delà de ce qui est nécessaire à la gestion de présence du club), et accepter ce risque résiduel comme une décision de projet plutôt que de le considérer réglé.

**API officielle FFHB alternative** : recherche web (WebSearch) — **aucune API publique/officielle documentée par la FFHB** n'a été trouvée permettant d'accéder aux données de calendrier des compétitions départementales. Pistes identifiées mais non officielles/non adaptées :
- Un dépôt GitHub communautaire (`KirianCaumes/Eventus`, branche `feature_new_ffhb-api`) qui référence une API FFHB non documentée officiellement (reverse engineering tiers, non stable ni garanti).
- `API-Sports` (api-sports.io) propose une API handball tierce et payante, mais couvre les compétitions majeures (pas les championnats départementaux amateurs comme le D2TM/D4TM 67) — non pertinente ici.
- La documentation officielle FFHB (`ffhandball.fr/vie-federale/documentation/`) ne référence aucune API publique.

Conclusion : pas d'alternative officielle crédible au scraping HTML pour ce niveau de compétition ; le scraping du JSON embarqué dans le SSR reste la seule option réaliste identifiée.

## 3. Fréquence de changement des données

Aucune API de webhook/notification n'existe : il n'est pas possible d'observer un flux d'événements en direct. Éléments observables/déductibles :
- Le champ `dateDernierUpdateEnfants` de l'objet `poule` (`"2026-08-22 23:04:30.000"` au moment du fetch) indique que la FFHB horodate les mises à jour de la poule (matchs ajoutés/modifiés) — utile comme indicateur de fraîcheur si on veut éviter de re-parser inutilement, mais il faut de toute façon refaire le fetch HTTP complet pour le lire (pas d'endpoint léger séparé identifié pour ne récupérer que ce champ).
- Dans les championnats amateurs départementaux (niveau SM1/SM2 Betschdorf), les reports de matchs et changements d'horaire sont **peu fréquents mais réels** (salle indisponible, conditions météo, forfait d'une équipe) et surviennent typiquement dans les jours précédant le week-end de la rencontre plutôt que loin à l'avance — observé indirectement par la présence, dans le JSON, du champ `"rematchDispo"` (indicateur de "rencontre à rejouer/reportée disponible") et de matchs avec `"date": null` (horaire pas encore fixé, cas rencontré en journée 4 lors du test).
- Il n'existe pas de donnée horodatée permettant de mesurer objectivement une fréquence moyenne de changement (pas d'historique consultable). L'estimation ci-dessus est qualitative, basée sur la structure observée et les pratiques usuelles des championnats amateurs — à traiter comme une hypothèse de travail, pas un fait vérifié.

## 4. Clé d'identité stable pour un Match

Recommandation : utiliser **`ext_rencontreId`** (ex. `"2659019"`) comme clé d'identité stable et unique d'un Match à travers les scrapes successifs.

Justifications :
- C'est l'identifiant "externe" FFHB de la rencontre (distinct du champ `id`, qui est probablement un identifiant interne à la base du plugin `smartfire`/WordPress et pourrait ne pas être garanti stable dans le temps de la même façon, même si dans les échantillons observés les deux se comportent de façon cohérente).
- Il est présent dès la première apparition du match dans le calendrier (dès la publication de la journée), y compris pour un match dont la date/heure n'est pas encore fixée (`"date": null`) — donc utilisable comme clé avant même que l'horaire soit connu.
- Il permet de détecter une **mise à jour** (changement de date/heure, ex. passage de `date: null` à une date réelle, ou report à une autre date) en comparant le contenu associé au même `ext_rencontreId` entre deux scrapes, plutôt que de créer un doublon de Match.
- Combiné à `equipe1Libelle`/`equipe2Libelle` (permettant de vérifier que Betschdorf SM1/SM2 est bien l'une des deux équipes, et de déterminer domicile/extérieur — convention observée : `equipe1` = équipe recevante, `equipe2` = équipe visiteuse) et à `journeeNumero`, cela donne une clé métier lisible en complément de la clé technique.
- À défaut de vouloir dépendre de ce champ propriétaire FFHB, une clé de secours calculable serait `(competition_url, poule_id, journee_numero, equipe1Id, equipe2Id)` mais elle est plus fragile (dépend de ne pas avoir de doublon d'affiche dans une même journée, ce qui n'arrive normalement pas) — `ext_rencontreId` reste préférable car directement fourni par la source.

## 5. Recommandations pour l'implémentation du scraping

- **Approche technique** : requêtes HTTP simples (`HttpClient` en C#, pas de navigateur headless nécessaire) vers les URLs de journée (`.../poule-{ext_pouleId}/journee-{N}/`), extraction de l'attribut `attributes` du `<smartfire-component name="competitions---rencontre-list">` (regex ou parseur HTML léger type AngleSharp/HtmlAgilityPack), puis `JSON.parse` /désérialisation .NET classique du JSON obtenu (après décodage des entités HTML `&quot;` etc.).
- **Découverte des journées** : au premier scrape, récupérer la page par défaut de la compétition pour lire `poule.journees` (liste des 22 journées avec dates), puis ne parcourir que les journées dont `date_fin` est proche ou future (pas la peine de re-scraper les journées passées, sauf pour rattraper un score si jamais utile plus tard — hors scope actuel puisque seuls les matchs à venir intéressent l'app).
- **Fréquence de polling recommandée** : un scrape **quotidien** (ex. tâche planifiée nocturne) suffit pour capter les reports/changements d'horaire dans un délai raisonnable, avec éventuellement un **scrape rapproché (toutes les 6-12h) dans les 48h précédant un match** déjà connu, pour capter un report de dernière minute avant l'affichage aux joueurs. Vu le faible volume (2 équipes, ~1 match/semaine chacune), le coût de ce polling est négligeable.
- **Gestion des CGU** : documenter dans le code/l'admin que la donnée provient du scraping FFHB à usage interne non commercial, avec un User-Agent identifiable (ex. `PresenceHandballBetschdorf/1.0 (+contact club)`) par courtoisie, sans nécessairement demander une autorisation formelle à la FFHB (jugé disproportionné pour ce cas d'usage), mais en gardant conscience du risque CGU documenté en section 2.
- **Robustesse du parsing** : gérer explicitement les rencontres avec `"date": null` (report/horaire à définir) sans planter, et re-vérifier périodiquement ces rencontres jusqu'à obtenir une date.
- **Séparation SM1/SM2** : deux compétitions/poules distinctes à scraper indépendamment (`191123` pour SM1, `191193` pour SM2) ; chaque Équipe du domaine (cf. CONTEXT.md) doit donc porter en configuration son URL de compétition + `ext_pouleId` FFHB.

## Sources consultées

- https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-02-2e-division-territoriale-masculins-32548/ (fetch `curl`, HTML brut)
- https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-04-4e-division-territoriale-masculins-32568/ (fetch `curl`, HTML brut)
- https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-02-2e-division-territoriale-masculins-32548/poule-191123/journee-4/ (fetch `curl`, vérification de la pagination par journée)
- https://www.ffhandball.fr/robots.txt (fetch `curl`)
- https://www.ffhandball.fr/conditions-generales-dutilisation/ (fetch WebFetch)
- https://www.ffhandball.fr/mentions-legales/ (fetch WebFetch)
- https://www.ffhandball.fr/wp-content/plugins/smartfire-blocks-project-library/build/static/js/main.7f7e3e19.js (fetch `curl`, inspection recherche d'endpoints API)
- https://www.ffhandball.fr/wp-content/plugins/smartfire-wordpress-block-engine/frontend/frontend.js (fetch `curl`, inspection recherche d'endpoints API)
- Recherche web (WebSearch) : "FFHB API officielle calendrier compétitions handball ffhandball.fr API publique" — pas d'API officielle publique trouvée ; pistes tierces non officielles identifiées (GitHub `KirianCaumes/Eventus`, `api-sports.io`).

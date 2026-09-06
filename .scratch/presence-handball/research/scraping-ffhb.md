# Faisabilité du scraping des matchs FFHB — Betschdorf SM1 / SM2

**Date de l'investigation :** 2026-08-23
**Méthode :** fetch HTTP direct (`curl`, User-Agent navigateur) des pages FFHB, du `robots.txt`, des CGU/mentions légales, des bundles JS du site, puis inspection du HTML brut servi **avant toute exécution JavaScript**. Toutes les affirmations ci-dessous sont appuyées par une observation directe datée du 2026-08-23.

---

## Résumé exécutif

- **Scrapable : oui, et beaucoup plus facilement qu'attendu.** Les pages FFHB sont rendues côté client par un moteur de blocs React (`smartfire`), **mais toutes les données de match sont sérialisées en JSON dans le HTML brut servi par le serveur**, dans l'attribut `attributes` d'un élément `<smartfire-component name='competitions---rencontre-list'>`. **Aucun headless browser n'est nécessaire** — un simple `GET` + extraction de l'attribut + `JSON.parse` suffit. En revanche, **les sélecteurs CSS/DOM classiques sont inutilisables** : l'élément est vide côté serveur.
- **Découverte majeure — un flux iCal officiel existe.** Le site expose `https://competition-calendar.ffhandball.fr/c-{competitionId}/s-{structureId}.ics`, soit pour Betschdorf : `c-32548/s-1393.ics` (SM1) et `c-32568/s-1393.ics` (SM2). Ce flux est fourni via un bouton « Ajouter les matchs à votre calendrier » de l'interface officielle, retourne du `text/calendar`, et contient date, heure, adversaire, **nom + adresse + coordonnées GPS de la salle**, et l'URL de la fiche de match. **Limite critique : il ne contient que les matchs dont la date/heure est déjà fixée** (3 matchs sur 20 pour SM1 au 2026-08-23) — il ne suffit donc pas à lui seul pour connaître le calendrier complet.
- **Une API JSON interne existe aussi, mais elle est délibérément obfusquée.** `https://www.ffhandball.fr/wp-json/competitions/v1/computeBlockAttributes?block=…` retourne les mêmes données en **7,6 Ko au lieu de 648 Ko** (×85), mais la réponse est chiffrée par XOR à clé répétée, la clé étant publiée dans un attribut `data-cfk` de la page d'accueil. **Je ne la recommande pas comme voie principale** : l'obfuscation signale une intention de ne pas voir cet endpoint consommé par des tiers (voir §2.5).
- **Contraintes légales : `robots.txt` totalement permissif, mais les CGU contiennent une clause restrictive explicite** interdisant « toute reproduction de tout ou partie du contenu du Site sur un quelconque support pour un usage privé, collectif ou professionnel ». C'est le principal point de vigilance du dossier (voir §2.2). Aucune API publique FFHB **documentée** n'existe.
- **Clé d'identité recommandée : `ext_rencontreId`** (identifiant numérique stable, présent dans le JSON et dans l'URL de la fiche de match `/rencontre-2659019/`). Alternative équivalente : le champ `id` interne, qui est exactement l'`UID` des événements du flux iCal.
- **Fréquence de re-scrape recommandée : 1 fois par jour** (les données amont sont synchronisées par batch nocturne — observé à `23:04` et `23:05`), avec le CDN qui cache les pages 1 heure (`max-age=3600`). Polling plus fréquent = gaspillage.

---

## Section 1 : Structure HTML/DOM et rendu JS

### 1.1 Le site est une app React WordPress, sans DOM rendu côté serveur

Les deux pages retournent bien du HTML (`HTTP 200`, ~650 KB) :

```
$ curl -sS -A "Mozilla/5.0 ..." -o sm1.html -w "HTTP %{http_code} size=%{size_download} type=%{content_type}\n" \
  "https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-02-2e-division-territoriale-masculins-32548/"
HTTP 200 size=647814 type=text/html; charset=UTF-8

$ ... 67-04-4e-division-territoriale-masculins-32568/
HTTP 200 size=651136 type=text/html; charset=UTF-8
```

Le stack est WordPress + React via un plugin propriétaire « smartfire » :

```html
<script src="https://www.ffhandball.fr/wp-includes/js/dist/vendor/react.min.js?ver=18.3.1.1"
<script src="https://www.ffhandball.fr/wp-content/plugins/smartfire-wordpress-block-engine/frontend/main.js?ver=3.1.0"
<script src="https://www.ffhandball.fr/wp-content/plugins/smartfire-blocks-project-library/build/static/js/main.7f7e3e19.js?ver=1786698694"
```

Il n'y a **ni `__NEXT_DATA__` ni `window.__NUXT__`** (grep négatif). Le HTML contient 19 éléments `<smartfire-component>`, et **tous sont vides** — vérifié : le nombre de balises ouvrantes égale le nombre de balises fermantes, et la balise fermante suit immédiatement la balise ouvrante :

```
count of <smartfire-component:  19
count of </smartfire-component>: 19

AFTER opening tag (next chars):
'</smartfire-component>\n    <div class="competition-right-col">\n        <smartfire-component name=\'competitions---mini-classement-or-ads\' ...'
```

**Conséquence :** aucun tableau HTML, aucune liste, aucune classe CSS de match n'est présente dans le HTML brut. Un grep de dates au format français (`sam. 12 sept.`, etc.) sur le HTML brut ne retourne **rien**. Un scraper basé sur des sélecteurs CSS/XPath sur le HTML brut échouerait.

### 1.2 …mais les données sont intégralement pré-sérialisées côté serveur

C'est le point décisif. Chaque composant reçoit ses props sous forme de **JSON HTML-échappé dans l'attribut `attributes`** :

```html
<smartfire-component name='competitions---rencontre-list' attributes="{&quot;ext_saison_id&quot;:&quot;22&quot;,&quot;url_competition_type&quot;:&quot;departemental&quot;,&quot;url_competition&quot;:&quot;67-02-2e-division-territoriale-masculins-32548&quot;,...,&quot;rencontres&quot;:[...]}"></smartfire-component>
```

Composants présents sur la page de compétition (identiques sur SM1 et SM2) :

| Composant | Intérêt |
|---|---|
| `competitions---rencontre-list` | **Les matchs de la journée sélectionnée** |
| `competitions---journee-selector` | Liste des 22 journées avec dates de début/fin |
| `competitions---poule-selector` | Poules de la compétition |
| `competitions---calendar-button` | Liste des équipes + `ext_competitionId` → sert à construire l'URL iCal |
| `competitions---mini-classement-or-ads` | Classement |

Après `html.unescape()` + `JSON.parse()` de `competitions---rencontre-list`, on obtient (extrait réel, SM1, journée 1) :

```json
{
  "ext_saison_id": "22",
  "url_competition": "67-02-2e-division-territoriale-masculins-32548",
  "poule": {
    "id": "239395",
    "ext_pouleId": "191123",
    "phaseId": "86012",
    "libelle": "D2TM67 PLE A",
    "journees": "[{\"journee_numero\":1,\"date_debut\":\"2026-09-11\",\"date_fin\":\"2026-09-13\"}, ... 22 entrées ...]",
    "dateDernierUpdateEnfants": "2026-08-22 23:04:30.000",
    "phase_competitionId": "29761"
  },
  "selected_numero_journee": "1",
  "rencontres": [
    {
      "id": "2879477",
      "ext_rencontreId": "2659019",
      "pouleId": "239395",
      "equipe1Id": "1772155",
      "equipe2Id": "1772158",
      "equipe1Score": null,
      "equipe2Score": null,
      "equipe1ScoreMT": null,
      "equipe2ScoreMT": null,
      "date": "2026-09-12T20:00:00+02:00",
      "fdmCode": "WAGSRSQ",
      "equipementId": "2067",
      "arbitre1": null, "arbitre1Id": null,
      "arbitre2": null, "arbitre2Id": null,
      "dateDernierUpdateEnfants": "2023-05-31 19:00:00.000",
      "journeeNumero": "1",
      "equipe1Libelle": "VOSGES DU NORD SM1",
      "equipe2Libelle": "BETSCHDORF SM1",
      "equipe1ShowLogo": "1", "equipe2ShowLogo": "1",
      "structure1Logo": "2023-06-20-1cc18809-8f30-46c0-817f-e99cac5fd793.jpg",
      "structure2Logo": "2015-09-27-4b87a4de-df5c-48b0-a39d-9b8e21004c64.jpg",
      "extPouleId": "191123",
      "rematchDispo": "0"
    }
  ]
}
```

**Mapping vers le domaine « Match » :**

| Besoin métier | Champ |
|---|---|
| Date + heure | `date` (ISO 8601 avec offset, ex. `2026-09-12T20:00:00+02:00`) — **`null` si non encore fixée** |
| Adversaire | `equipe1Libelle` ou `equipe2Libelle` (celui qui n'est pas `BETSCHDORF SM1/SM2`) |
| Domicile / extérieur | **`equipe1` = équipe recevante**, `equipe2` = visiteur. Vérifié : J1 SM1 = `VOSGES DU NORD SM1 vs BETSCHDORF SM1` et le flux iCal donne `LOCATION: GYMNASE DE MONTROUGE, NIEDERBRONN LES BAINS` (la salle de Vosges du Nord) → donc extérieur pour Betschdorf. |
| Salle | `equipementId` (id numérique) — le libellé/adresse complète n'est **pas** dans la liste, il faut la fiche de match ou le flux iCal |
| N° de journée | `journeeNumero` |
| Feuille de match | `fdmCode` → PDF sur `https://fdm.fdme.ffhandball.fr/W/A/G/S/WAGSRSQ.pdf` |

### 1.3 Pagination par journée : URL server-rendered, pas d'XHR

Une seule journée est présente par page (`selected_numero_journee`). La navigation entre journées se fait par **changement d'URL avec rendu serveur**, pas par appel API asynchrone :

```
$ curl -o - ".../67-02-2e-division-territoriale-masculins-32548/poule-191123/journee-5/"
HTTP 200 size=647627
→ selected_numero_journee: 5, nb rencontres: 5   ✔ données de la journée 5
```

Le pattern d'URL confirmé est :

```
https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/{slug-competition-{id}}/poule-{ext_pouleId}/journee-{N}/
```

Un pattern `equipe-{ext_equipeId}` a été testé et **retourne 404** — il n'existe pas de page « calendrier de mon équipe » filtrée. Pour obtenir tous les matchs d'une équipe il faut **itérer les 22 journées** (22 requêtes × ~650 KB ≈ 14 MB par compétition), **ou** utiliser le flux iCal (§2.3).

J'ai vérifié qu'aucun endpoint JSON client-side n'est utilisé : grep sur `main.7f7e3e19.js` et sur les chunks de blocs ne retourne que `media-logos-clubs.ffhandball.fr` et `media-logos-competitions.ffhandball.fr` (CDN d'images). L'API REST WordPress est par ailleurs **désactivée / vidée** :

```
$ curl "https://www.ffhandball.fr/wp-json/"
{"name":"FFHandball",...,"namespaces":[],...,"routes":[],...}
```

### 1.4 Fiche de match individuelle — la salle complète

`https://www.ffhandball.fr/competitions/.../poule-191123/rencontre-2659019/` (HTTP 200) contient des composants supplémentaires, également pré-sérialisés côté serveur :

```json
// competitions---rencontre-salle
{
  "equipement": {
    "id": "2067",
    "ext_equipementId": "2288",
    "libelle": "GYMNASE DE MONTROUGE",
    "rue": "8 rues des soeurs",
    "codePostal": "67110",
    "ville": "NIEDERBRONN LES BAINS",
    "latitude": "48.95668",
    "longitude": "7.63605"
  },
  "mapsApiKey": "AIzaSy..."   // (clé Google Maps exposée en clair dans le HTML public — pas notre problème, mais à ne pas réutiliser)
}
```

```json
// competitions---rencontre-fdm-button
{ "url": "https://fdm.fdme.ffhandball.fr/W/A/G/S/WAGSRSQ.pdf" }
```

> ⚠️ **Piège d'implémentation :** la fiche de match donne `"date": "2026-09-12 18:00:00.000"` (naïve, **en UTC**) alors que la liste donne `"date": "2026-09-12T20:00:00+02:00"` (Paris). Les deux désignent le même instant. **Préférer la liste**, qui porte l'offset explicitement.

---

## Section 2 : robots.txt, CGU, API officielle

### 2.1 robots.txt — permissif

`https://www.ffhandball.fr/robots.txt` (HTTP 200), contenu intégral :

```
# START YOAST BLOCK
# ---------------------------
User-agent: *
Disallow:

Sitemap: https://www.ffhandball.fr/sitemap_index.xml
# ---------------------------
# END YOAST BLOCK
```

`Disallow:` vide = **aucune restriction de crawl**. Le fichier est généré par le plugin SEO Yoast (valeur par défaut), ce n'est donc pas une autorisation réfléchie, mais techniquement rien n'est interdit.

Le sous-domaine `competition-calendar.ffhandball.fr` **n'a pas de robots.txt** (HTTP 404) — donc pas de restriction non plus. Les réponses iCal portent cependant l'en-tête `X-Robots-Tag: noindex` (interdiction d'**indexation**, pas de récupération).

### 2.2 CGU — clause restrictive explicite ⚠️

- `https://www.ffhandball.fr/mentions-legales/` → **HTTP 200**. Contenu vérifié : uniquement éditeur (FFHandball, 1 rue Daniel Costantini, Créteil ; directeur de publication Philippe Bana) et hébergeur (AWS EMEA SARL, Luxembourg). **Aucune clause anti-scraping.**
- `https://www.ffhandball.fr/conditions-generales-dutilisation/` → **HTTP 200**. Contient la clause suivante, section « *L'accès au Site : la licence d'utilisation du contenu du Site* », citée verbatim :

> « Du seul fait de sa connexion au Site, l'Internaute reconnaît accepter de la FFHANDBALL une licence d'usage du contenu du Site strictement limitée aux conditions impératives suivantes : – La présente licence est accordée à titre non exclusif, elle n'est pas transmissible. – **Le droit d'usage conféré à l'Internaute est personnel et privé, c'est-à-dire que toute reproduction de tout ou partie du contenu du Site sur un quelconque support pour un usage privé, collectif ou professionnel, est prohibée.** Il en est de même pour toute communication du contenu par voie électronique, notamment mais non limitativement par intranet ou extranet. – Cette licence comprend uniquement l'autorisation de reproduire pour stockage aux fins de représentation sur écran monoposte et de reproduction en un exemplaire, pour copie de sauvegarde et tirage papier. Elle comprend également l'autorisation d'envoyer par courrier électronique un article du Site à un ami. – **Tout autre usage est soumis à l'autorisation préalable et expresse de la FFHANDBALL.** La violation de ces dispositions soumet le contrevenant et toutes personnes responsables aux peines pénales et civiles prévues par la loi française. »

`https://www.ffhandball.fr/cgu/` → 404 ; `https://www.ffhandball.fr/politique-de-confidentialite/` → 200 (non analysée, hors sujet scraping).

**Lecture factuelle :** les CGU ne mentionnent nulle part les mots « scraping », « robot », « extraction automatisée » ou « aspiration » (grep négatif sur ces termes). La clause est une clause de licence de contenu générique et large, qui interdit littéralement la reproduction pour « usage collectif » — ce qui couvre par la lettre un affichage de calendrier dans une app de club. Il n'y a **pas** de clause visant spécifiquement l'automatisation.

**Ce que je ne peux pas conclure ici :** je ne suis pas en mesure de qualifier juridiquement la portée réelle de cette clause (opposabilité d'une clause d'adhésion par simple connexion, articulation avec le droit des bases de données L.342-1 CPI, et avec la question de savoir si un calendrier de matchs constitue une « information brute » non protégeable). **Ceci n'est pas un avis juridique.** Point à trancher par le porteur du projet — voir recommandations §5.4.

### 2.3 Le flux iCal officiel — la vraie alternative au scraping HTML

En désassemblant le chunk JS du bouton « Ajouter les matchs à votre calendrier », j'ai trouvé le constructeur d'URL du flux (fichier `1804.1cd7c522.chunk.js`) :

```js
y = window.FFHANBALL_CALENDAR_COMPETITIONS ?? "competition-calendar.ffhandball.fr",
b = (e, t) => (!s.BB || window.location.hostname.includes("preprod.aws") || window.location.hostname.includes("staging"))
  ? `${window.location.hostname}/competitions/calendrier/c-${e}/s-${t}.ics`
  : `${y}/c-${e}/s-${t}.ics`
```

avec, dans le composant :

```js
const s = q.cj(l, e?.ext_structureId ?? 0), r = `webcal://${s}`;
switch (n) {
  case "apple":  return r;
  case "ical":
  case "google": return `https://${s}`
}
```

→ **`https://competition-calendar.ffhandball.fr/c-{ext_competitionId}/s-{ext_structureId}.ics`**

Paramètres pour Betschdorf, tous lus directement dans le HTML des pages :

| | `ext_competitionId` | `ext_structureId` | URL |
|---|---|---|---|
| SM1 | `32548` | `1393` | `https://competition-calendar.ffhandball.fr/c-32548/s-1393.ics` |
| SM2 | `32568` | `1393` | `https://competition-calendar.ffhandball.fr/c-32568/s-1393.ics` |

(`ext_competitionId` provient de `competitions---calendar-button` ; il est aussi le suffixe du slug d'URL. `ext_structureId: "1393"` est l'id de la structure Betschdorf, lisible dans la liste `equipes` : `{"libelle":"BETSCHDORF SM1", "ext_structureId":"1393", ...}`.)

Réponse observée :

```
HTTP/1.1 200 OK
Content-Type: text/calendar;charset=UTF-8
Content-Length: 2897
Cache-Control: public, max-age=3600, stale-while-revalidate=3600, stale-if-error=86400, proxy-revalidate
Content-Disposition: attachment; filename="matchs.ics"
X-Robots-Tag: noindex
X-Cache: Miss from cloudfront
Server: Apache / X-Powered-By: PHP/8.4.24
```

Contenu (SM1, extrait réel) :

```ics
BEGIN:VCALENDAR
VERSION:2.0
PRODID:spatie/icalendar-generator
NAME:Matchs de BETSCHDORF dans 67-02 2E DIVISION TERRITORIALE MASCULINS
BEGIN:VEVENT
UID:2879477
DTSTAMP:20260823T152503Z
DTSTART;TZID=Europe/Paris:20260912T200000
DTEND;TZID=Europe/Paris:20260912T213000
SUMMARY:VOSGES DU NORD SM1 vs BETSCHDORF SM1
DESCRIPTION:67-02 2E DIVISION TERRITORIALE MASCULINS - Journée 1
URL:https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-02-2e-division-territoriale-masculins-32548/poule-191123/rencontre-2659019/
LOCATION:GYMNASE DE MONTROUGE\, 8 rues des soeurs 67110\, NIEDERBRONN LES BAINS
GEO:48.95668;7.63605
X-APPLE-STRUCTURED-LOCATION;...;X-TITLE=GYMNASE DE MONTROUGE:geo:48.95668,7.63605
END:VEVENT
...
```

**Avantages** : format stable et standard, ~2,9 KB au lieu de 14 MB, `UID` = clé d'identité, `LOCATION` + `GEO` résolus (évite un second fetch de la fiche de match), `DESCRIPTION` porte le n° de journée, `URL` porte l'`ext_rencontreId`.

**Limites mesurées** :
1. **Il ne contient que les matchs datés.** SM1 → 3 `VEVENT` seulement ; SM2 → 2 `VEVENT`. Les identifiants correspondent exactement aux 3 (resp. 2) matchs dont `date != null` dans le scraping HTML (voir §3.1). Un match sans horaire fixé est purement absent du flux.
2. `DTSTAMP` vaut l'heure de génération du fichier, **pas** la date de dernière modification de la donnée → inutilisable comme signal de changement.
3. Le flux est **par club × compétition** (`s-` = structure, pas équipe). Ici sans ambiguïté (1 équipe Betschdorf par compétition), mais ce n'est pas un flux « par équipe » au sens strict.
4. C'est une **URL non documentée**, reconstruite depuis le bundle JS. Elle peut changer sans préavis (le chunk est versionné par hash).

### 2.4 Pas d'API publique FFHB documentée

Recherches menées (WebSearch + vérification en première main de chaque piste). Aucune documentation d'API publique FFHB pour les compétitions/calendriers n'existe. Inventaire de ce qui a été examiné :

| Piste | Statut vérifié | Pertinence pour ce projet |
|---|---|---|
| **API REST WordPress du site** | `https://www.ffhandball.fr/wp-json/` → 200 mais `"namespaces":[]`, `"routes":[]` | ❌ index vidé — mais **des routes existent quand même**, elles sont juste masquées (voir §2.5) |
| **`extraction.gesthand.net`** (« GH Extraction ») | 200, `<title>GH Extraction</title>`, **connexion requise** | ❌ back-office fédéral, réservé aux dirigeants authentifiés — pas une API |
| **Documentation officielle FFHB** `ffhandball.fr/vie-federale/documentation/` | 200 | ❌ ne référence **aucune** API publique |
| **`KirianCaumes/Eventus`**, branche `feature_new_ffhb-api` | Dépôt 200, branche 200. Plugin WordPress PHP, « manage handball teams results through FFHB website ». **Dernier push `2023-06-06`, 0 star, non archivé** | ⚠️ obsolète (3 ans, antérieur à l'architecture actuelle du site) **mais c'est lui qui a permis d'identifier l'API interne §2.5** |
| **API-Sports** (`api-sports.io`) | endpoint doc → 403 sur fetch direct (protection anti-bot), non vérifiable en première main | ❌ API tierce **payante**, couvre les compétitions majeures ; **ne couvre pas** les championnats départementaux amateurs type D2TM/D4TM 67 |
| **Apps officielles FFHandball / FDME** (iOS + Android) | non investiguées | ❓ consomment nécessairement une API interne ; l'identifier exigerait d'intercepter le trafic d'une app mobile — **hors périmètre** |

Contact technique identifié via les fiches des apps officielles : `digital@ffhandball.net`.

**Conclusion §2.4 :** aucune API JSON *publique et documentée*. Trois voies d'accès programmatique sans authentification existent : (a) le HTML pré-sérialisé (§1), (b) le flux iCal (§2.3), (c) l'API interne obfusquée (§2.5). Les trois tapent le même backend Gesthand et sont servies par le même CloudFront — **aucune n'est plus « fraîche » qu'une autre** (cf. §3.2, batch nocturne commun).

### 2.5 L'API interne `computeBlockAttributes` — fonctionnelle mais obfusquée ⚠️

Le plugin `Eventus` (ligne `private $_baseUrl = "https://www.ffhandball.fr/wp-json/competitions/v1/computeBlockAttributes";` dans `admin/business/seeker.php`) révèle un endpoint que l'index `wp-json` ne liste pas. **Vérifié fonctionnel le 2026-08-23**, malgré ses 3 ans :

```
GET https://www.ffhandball.fr/wp-json/competitions/v1/computeBlockAttributes
      ?block=competitions---rencontre-list
      &ext_saison_id=22
      &url_competition_type=departemental
      &url_competition=67-02-2e-division-territoriale-masculins-32548
      &ext_poule_id=191123
      &numero_journee=5
→ HTTP 200, corps = chaîne JSON contenant du base64 :
  "TVE/LwNtSgUKBzxZOR0UEHFBcEFTSFgRAQg4GS0KCR1CGi4+GFxmEBoENhVcVlIeaRYwHy4XDhYGBxMPMAJbQhRRdnUC…"
```

La réponse est chiffrée. L'algorithme (repris de `admin/business/decipher.php`, qui cite lui-même `smartfire-blocks-project-library/build/static/js/shared/utils.ts`) est un **XOR à clé répétée sur le base64 décodé** :

```python
data = base64.b64decode(json.loads(response_body))
clear = bytes(c ^ ord(KEY[i % len(KEY)]) for i, c in enumerate(data))
payload = json.loads(clear)
```

La clé est publiée en clair dans le HTML, attribut `data-cfk` de l'élément racine (unique occurrence de `data-*` de toute la page) :

```html
… wp-child-theme-ffhandball frontend" data-cfk="6sZWw29dctS7ftp2KcBsqdzdsdgzBgyx" data-competition_page_type="competition…
```

**Résultat du déchiffrement — données strictement identiques au scraping HTML** (journée 5, SM1) :

```
payload chiffré: 7639 octets  (vs ~648000 pour la page HTML)
keys: ['ext_saison_id', …, 'poule', 'selected_numero_journee', 'rencontres']
selected_numero_journee: 5
  2879497 2659039 J5 None                      | HOCHFELDEN DETTWILLER SM2 vs BETSCHDORF SM1
  2879498 2659040 J5 None                      | HOERDT SM2 vs STBG ACHENHEIM TRUCHTERSHEIM SM1
  2879499 2659041 J5 None                      | STRASBOURG SUD SM2 vs BISCHWILLER SM1
  2879501 2659043 J5 2026-11-07T18:00:00+01:00 | HAGUENAU SM3 vs VAL DE MODER SM1
  2879502 2659044 J5 2026-11-08T14:00:00+01:00 | HBC RHENAN SM2 vs WISSEMBOURG SM1
```

Mêmes `id`, mêmes `ext_rencontreId`, mêmes dates que le scrape HTML de la même journée — **c'est bien la même source, pour 1/85e du volume**.

**Pourquoi je ne la recommande pas comme voie principale**, malgré son efficacité :

1. **L'obfuscation est un signal d'intention.** Un XOR à clé publiée n'offre aucune sécurité réelle — c'est du chiffrement décoratif. Sa seule fonction plausible est de **décourager la consommation directe par des tiers**. Passer outre affaiblit nettement la position du projet vis-à-vis de la clause CGU du §2.2 : on ne peut plus soutenir qu'on lit une page publique, on réimplémente un déchiffrement destiné au client officiel.
2. **Fragilité opérationnelle.** La clé `data-cfk` peut être rotée à tout moment (il faudrait la re-scraper à chaque exécution, depuis la page d'accueil, comme le fait `Eventus`). L'endpoint n'est pas listé dans `wp-json`, donc non contractuel. L'algorithme est référencé dans un `utils.ts` de bundle versionné par hash.
3. **Le gain réel est faible dans notre cas.** Avec la stratégie iCal du §5.2, le régime nominal coûte déjà ~5 Ko/jour. Le volume HTML (14 Mo) ne concerne que le rattrapage mensuel, et peut de toute façon être évité par la sentinelle `dateDernierUpdateEnfants` (§5.2-D). Autrement dit : **on paierait un risque juridique et une dette de fragilité pour optimiser une opération déjà rare.**

**Position retenue :** documenter l'existence de cette API (fait ici), ne pas la câbler, et **la mentionner explicitement dans l'email à `digital@ffhandball.net`** (§5.4) — « existe-t-il un accès API pour les clubs ? nous avons vu `computeBlockAttributes` mais ne souhaitons pas l'utiliser sans accord ». C'est à la fois honnête et la meilleure chance d'obtenir un accès propre.

> **Non vérifié :** je voulais tester si l'API accepte un filtre `ext_equipe_id` (ce qui donnerait tous les matchs d'une équipe en **une** requête — `seeker.php` construit des URLs de la forme `…/equipe-{ext_equipeId}`). **Le test a été bloqué par une restriction d'exécution de mon environnement et je ne l'ai pas contourné.** À vérifier si la piste API est un jour retenue. Noter que la page HTML `…/equipe-2128600/` retourne 404 (§1.3), donc le filtre n'existe peut-être qu'au niveau API, ou pas du tout.

---

## Section 3 : Fréquence de changement des données

### 3.1 Observation clé : au 2026-08-23, l'immense majorité des matchs n'ont pas encore d'horaire

J'ai scrapé **les 22 journées des deux compétitions** et extrait tous les matchs impliquant Betschdorf :

| | Matchs Betschdorf | Avec date/heure | Sans date/heure (`date: null`) |
|---|---|---|---|
| **SM1** (D2TM67 PLE A) | 20 | **3** | 17 |
| **SM2** (D4TM67 PLE A) | 18 | **2** | 16 |

Extrait brut du résultat pour SM1 :

```
 J 1 id=2879477 ext=2659019 date=2026-09-12T20:00:00+02:00 equipementId=2067  | VOSGES DU NORD SM1 vs BETSCHDORF SM1
 J 2 id=2879482 ext=2659024 date=None                      equipementId=None  | BETSCHDORF SM1 vs HBC RHENAN SM2
 J 3 id=2879487 ext=2659029 date=2026-09-27T16:00:00+02:00 equipementId=5517  | HAGUENAU SM3 vs BETSCHDORF SM1
 J 4 id=2879492 ext=2659034 date=None                      equipementId=None  | BETSCHDORF SM1 vs STRASBOURG SUD SM2
 ...
 J13 id=2879548 ext=2659090 date=2027-02-06T18:30:00+01:00 equipementId=2038  | HBC RHENAN SM2 vs BETSCHDORF SM1
 ...
 J22 id=2879604 ext=2659146 date=None                      equipementId=None  | HOERDT SM2 vs BETSCHDORF SM1
```

**Trois enseignements forts :**

1. **La liste des oppositions (qui contre qui, quelle journée) est déjà entièrement fixée** — les 22 journées sont générées, chaque match a déjà son `id` et son `ext_rencontreId` définitifs, même sans horaire. Le calendrier structurel est donc stable dès maintenant.
2. **Les horaires arrivent progressivement.** C'est le fonctionnement normal des championnats territoriaux : le club recevant déclare son créneau de gymnase, souvent journée par journée et parfois quelques semaines seulement avant l'échéance. La saison démarre le 2026-09-11 (journée 1) ; 3 semaines avant, seuls 3 matchs sur 20 sont horodatés. **Le flux de mises à jour va donc être soutenu de septembre à mai.**
3. **`equipementId` (la salle) est `null` en même temps que `date`** → la salle et l'horaire sont renseignés ensemble. L'app ne pourra afficher un lieu qu'une fois le match daté.

Journées sans match pour Betschdorf : SM1 → J9 et J20 ; SM2 → J3, J7, J14, J18 (poules à nombre impair d'équipes → journées d'exemption). Le scraper doit tolérer l'absence de match sur une journée.

### 3.2 Cadence de synchronisation du backend : batch nocturne quotidien

Le champ `dateDernierUpdateEnfants` de la poule donne l'horodatage de la dernière mise à jour de ses enfants (matchs) :

| Compétition | `poule.dateDernierUpdateEnfants` |
|---|---|
| SM1 (poule 239395 / ext 191123) | `2026-08-22 23:04:30.000` |
| SM2 (poule 239426 / ext 191193) | `2026-08-22 23:05:33.000` |

Deux poules différentes mises à jour à **63 secondes d'intervalle, un samedi soir à 23h04**, la veille de l'observation. C'est la signature nette d'un **job batch nocturne** qui synchronise Gesthand → site public, poule par poule. Il n'y a donc **aucun intérêt à interroger le site plus d'une fois par jour** : la donnée amont ne bouge qu'une fois par nuit.

À noter : `rencontre.dateDernierUpdateEnfants` vaut `2023-05-31 19:00:00.000` sur tous les matchs observés (valeur sentinelle/héritée) — **ce champ-là est inutilisable** comme détecteur de changement au niveau match. Seul celui de la poule est exploitable.

### 3.3 Cache CDN : 1 heure

```
$ curl -I ".../poule-191123/journee-2/"
cache-control: public, max-age=3600, stale-while-revalidate=3600, stale-if-error=86400, proxy-revalidate
x-cache: Miss from cloudfront
via: 1.1 ...cloudfront.net (CloudFront)
```

Même politique sur le flux iCal. **Plancher effectif de fraîcheur : 1 heure.** Toute requête plus fréquente retourne la même réponse cachée.

### 3.4 Estimation de fréquence de changement

Synthèse (l'estimation est déduite des observations ci-dessus, elle n'est pas mesurée dans le temps — je n'ai qu'un seul point de mesure, le 2026-08-23) :

| Type de changement | Fréquence estimée | Base |
|---|---|---|
| Création/suppression d'un match | ~nulle en cours de saison | les 22 journées et tous les `ext_rencontreId` sont déjà générés |
| **Passage de `date: null` → date fixée** | **le changement dominant ; ~35 événements à venir sur les deux équipes** | 33 matchs sur 38 sont encore sans horaire |
| Modification d'un horaire déjà fixé (report, changement de créneau) | quelques unités par saison et par équipe — usuel en championnat amateur (indisponibilité de gymnase, arbitres, effectifs) | pratique connue des championnats territoriaux ; le site expose d'ailleurs un composant `competitions---rematch` et un champ `rematchDispo` pour les matchs à rejouer |
| Ajout des scores | après chaque match joué | `equipe1Score`/`equipe2Score` actuellement `null` |
| Propagation d'un changement vers le site public | **~24 h** (batch nocturne) + jusqu'à 1 h de cache CDN | §3.2 + §3.3 |

**Point d'attention métier :** avec une propagation à J+1, un report décidé la veille d'un match peut n'apparaître sur le site public qu'après l'heure initialement prévue. **Le scraping FFHB ne peut donc pas être la source de vérité temps réel pour un report de dernière minute.** L'app doit permettre une correction manuelle par un dirigeant.

---

## Section 4 : Clé d'identité stable pour un Match

Il existe **deux identifiants numériques stables**, tous deux directement lisibles :

### Recommandation : `ext_rencontreId`

```json
{ "id": "2879477", "ext_rencontreId": "2659019", ... }
```

Pourquoi celui-ci :

1. **Il est dans l'URL canonique de la fiche de match** — donc c'est l'identifiant que la FFHB expose publiquement et s'engage implicitement à ne pas casser :
   ```
   https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-02-2e-division-territoriale-masculins-32548/poule-191123/rencontre-2659019/
   ```
2. **Il est présent dans le flux iCal**, dans le champ `URL:` de chaque `VEVENT` → la même clé fonctionne quelle que soit la source d'ingestion choisie (HTML ou iCal).
3. **Il est attribué avant même que le match ait une date.** Vérifié : `J 2 id=2879482 ext=2659024 date=None`. C'est décisif — l'identité ne dépend d'aucun attribut mutable.
4. Le préfixe `ext_` désigne l'identifiant du **système amont (Gesthand)**, dont le site public n'est qu'un miroir. Il est donc au moins aussi stable que l'`id` interne du site.

### Alternative équivalente : `id`

Le champ `id` (`2879477`) est **exactement l'`UID` de l'événement iCal** :

```ics
BEGIN:VEVENT
UID:2879477
SUMMARY:VOSGES DU NORD SM1 vs BETSCHDORF SM1
```

C'est donc l'identifiant que la FFHB elle-même utilise comme clé d'unicité de calendrier — un argument fort. Correspondances vérifiées sur les 3 matchs datés de SM1 (`2879477`, `2879487`, `2879548`) : les 3 `UID` du flux iCal, à l'identique.

### Ce qui est stable / mutable

| Champ | Rôle | Stable ? |
|---|---|---|
| `ext_rencontreId` | **clé d'identité** | ✅ |
| `id` | clé d'identité alternative (= `UID` iCal) | ✅ |
| `pouleId`, `extPouleId`, `journeeNumero`, `equipe1Id`, `equipe2Id` | contexte | ✅ (dans une saison) |
| `date`, `equipementId`, `fdmCode` | attributs mutables | ❌ **c'est ce qu'on surveille** |
| `equipe1Score`, `equipe2Score`, `arbitre1`, `arbitre2` | remplis après/avant le match | ❌ |

⚠️ **Portée saisonnière.** L'`ext_saison_id` (`22` = saison 2026-2027) est dans l'URL et les ids de match sont propres à la saison. La clé de persistance en base doit être **`(saison, ext_rencontreId)`** — ou au minimum stocker la saison à côté, pour ne pas risquer une collision d'ids entre saisons (non vérifié, mais prudent).

⚠️ **Ne pas dériver la clé de `(date, adversaire)`** : `date` est précisément l'attribut qui change, et 33 matchs sur 38 l'ont à `null` aujourd'hui. Un upsert sur `(date, adversaire)` créerait un doublon à chaque report. Un upsert sur `(saison, ext_rencontreId)` détecte proprement « heure modifiée » vs « nouveau match ».

---

## Section 5 : Recommandations concrètes pour l'implémentation

### 5.1 Approche technique : HTTP simple, pas de headless browser

**Aucun Playwright/Puppeteer nécessaire.** Le pipeline est :

```
GET page  →  regex sur <smartfire-component name='competitions---rencontre-list' attributes="…">
          →  décodage des entités HTML (&quot; → ")
          →  JSON.parse
          →  objets `rencontres` typés
```

Extraction (référence, telle qu'utilisée pour cette étude) :

```python
import re, html, json
m = re.search(
    r"<smartfire-component\s+name='competitions---rencontre-list'\s+attributes=\"(.*?)\"\s*>",
    page_html, re.S)
data = json.loads(html.unescape(m.group(1)))
matches = data["rencontres"]          # liste d'objets match
poule   = data["poule"]               # dont dateDernierUpdateEnfants
```

C'est **plus robuste qu'un scraping DOM** : on consomme les props que l'app React consomme elle-même, pas un rendu HTML cosmétique. Le point de fragilité se déplace vers le **nom du composant** (`competitions---rencontre-list`) et le **schéma JSON** — à protéger par un parsing validé (Zod/Pydantic) qui échoue bruyamment plutôt que silencieusement.

Bénéfice secondaire : le schéma JSON est **identique** à celui servi par l'API interne (§2.5). Si un accord FFHB permettait un jour de basculer sur l'API, seule la couche transport changerait — le parsing et le mapping domaine resteraient inchangés. Cela vaut la peine d'isoler la récupération derrière une interface étroite (`fetchJournee(pouleId, n) -> RencontreList`).

### 5.2 Stratégie d'ingestion recommandée : **hybride, iCal en primaire**

Le flux iCal est nettement plus économique et plus riche (salle + GPS inclus), mais **aveugle aux matchs non datés**. Le HTML est exhaustif mais coûteux (22 requêtes × 650 KB). D'où :

**A. Amorçage du calendrier — 1× par saison, puis mensuel (scraping HTML)**
- Itérer `journee-1/` … `journee-22/` sur les deux poules (`191123` pour SM1, `191193` pour SM2).
- Créer un `Match` par `ext_rencontreId` impliquant `BETSCHDORF SM1` / `BETSCHDORF SM2`, y compris ceux avec `date: null` (statut « date à confirmer »).
- 44 requêtes au total, à espacer (≥1 s entre deux) — cadence négligeable pour le site.

**B. Suivi quotidien — 2 requêtes/jour (iCal)**
- `GET https://competition-calendar.ffhandball.fr/c-32548/s-1393.ics` (SM1)
- `GET https://competition-calendar.ffhandball.fr/c-32568/s-1393.ics` (SM2)
- Pour chaque `VEVENT` : `UID` → match existant ; `DTSTART` → horaire ; `LOCATION`/`GEO` → salle ; `SUMMARY` → adversaire ; `DESCRIPTION` → journée.
- Effets à traiter : (i) un `UID` **apparaît** → une date vient d'être fixée ; (ii) un `DTSTART` **change** → report/changement d'horaire → mettre à jour, ne pas créer de doublon ; (iii) un `UID` **disparaît** → date dé-fixée ou match annulé → repasser en « date à confirmer ».
- Coût : ~5 KB/jour au total. C'est l'option la plus légère et la plus respectueuse.

**Fenêtre de polling suggérée : 1×/jour, vers 06h00 Europe/Paris** — après le batch nocturne FFHB (observé ~23h05) et hors des heures de pointe du site. Aller au-delà est inutile : le CDN cache 1 h et la donnée amont ne bouge qu'une fois par nuit.

**C. Rattrapage mensuel (HTML)**
Relancer (A) une fois par mois pour capter tout match que l'iCal ne peut pas voir (nouvel appariement, match à rejouer via `rematchDispo`/`competitions---rematch`, correction de poule).

**D. Optimisation possible** — utiliser `poule.dateDernierUpdateEnfants` (lisible en 1 requête sur la page de compétition) comme sentinelle : si l'horodatage est inchangé depuis le dernier passage, sauter le rattrapage complet. Économise 43 requêtes sur 44.

### 5.3 Hygiène de scraping

- **User-Agent identifiant et joignable**, ex. `PresenceHandball/1.0 (+contact@…; club Betschdorf)`. Ne pas usurper un UA navigateur en production.
- **Respecter `Cache-Control: max-age=3600`** : ne jamais re-requêter la même URL en moins d'une heure. Envoyer `If-None-Match`/`If-Modified-Since` et traiter les `304`.
- **Backoff exponentiel** sur 429/5xx ; jamais de retry immédiat en boucle.
- **Un seul scrape centralisé côté serveur**, jamais un fetch par utilisateur de l'app. Une app à 30 joueurs qui rafraîchit à l'ouverture = 30× le trafic pour la même donnée.
- **Tolérer les journées vides** (J9/J20 pour SM1, J3/J7/J14/J18 pour SM2) et **`date: null`** — ce sont des cas normaux, pas des erreurs.
- **Alerter en cas de rupture de schéma** (composant absent, champ manquant, `rencontres` vide sur toutes les journées) plutôt que d'écrire des données vides en base.
- **Modéliser `date` comme optionnelle dans le domaine.** C'est aujourd'hui le cas de 33 matchs sur 38 : ce n'est pas un cas limite, c'est le cas majoritaire. Un `Rdv` de type Match doit pouvoir exister avec « date à confirmer » et ne demander de réponse de présence qu'une fois daté.
- **Parser `date` en respectant l'offset fourni** (`+02:00` l'été, `+01:00` l'hiver) et persister en UTC + `Europe/Paris` pour l'affichage. Ne pas se fier à la variante naïve de la fiche de match (§1.4).
- Envisager de **conserver le HTML/ICS brut de chaque scrape** quelques semaines : en cas de bug d'extraction, on rejoue sans re-solliciter la FFHB.

### 5.4 Point légal à trancher avant mise en production ⚠️

Le `robots.txt` n'oppose aucune restriction, mais la clause de licence des CGU (§2.2) interdit littéralement la reproduction du contenu pour un « usage collectif ». Une app de club diffusant les calendriers FFHB à ses joueurs entre par la lettre dans ce périmètre. Actions concrètes suggérées :

1. **Écrire à `digital@ffhandball.net`** (contact identifié via les fiches des applications officielles) pour demander une autorisation d'usage — ou simplement demander s'il existe un accès API pour les clubs. Mentionner explicitement qu'on a identifié `computeBlockAttributes` (§2.5) mais qu'on ne souhaite pas l'utiliser sans accord : c'est honnête, et c'est la meilleure chance d'obtenir un accès propre plutôt qu'un blocage. Le coût est d'un email, et une réponse écrite lève tout le risque.
2. **Argument à mettre en avant** : l'usage est non commercial, interne au club Betschdorf, limité aux matchs de ses propres équipes, et repose sur un flux iCal que la FFHB publie elle-même via un bouton « Ajouter les matchs à votre calendrier » — c'est-à-dire un usage explicitement prévu par le site.
3. **Réduire la surface** : ne consommer que le flux iCal des deux équipes du club en régime nominal (option B), ce qui est très exactement l'usage prévu par la fonctionnalité officielle. Le scraping HTML exhaustif (option A/C) reste nécessaire mais peut être rare (mensuel).
4. **Ne pas republier** les données au-delà du club (pas d'exposition publique du calendrier scrapé, pas de revente, pas de réindexation — cf. `X-Robots-Tag: noindex`).
5. **Prévoir la saisie manuelle en secours**, ce qui est de toute façon nécessaire pour les reports de dernière minute (§3.4) et rend le projet non bloqué par une éventuelle réponse négative.

> Rappel : je ne suis pas en mesure de fournir un avis juridique sur l'opposabilité de cette clause. Le contenu ci-dessus est un relevé factuel du texte des CGU et des pistes pratiques, pas une analyse de droit.

### 5.5 Constantes à câbler

```
Saison             : ext_saison_id = 22  (2026-2027)

SM1
  slug             : 67-02-2e-division-territoriale-masculins-32548
  ext_competitionId: 32548
  ext_pouleId      : 191123   (poule interne 239395, "D2TM67 PLE A")
  ics              : https://competition-calendar.ffhandball.fr/c-32548/s-1393.ics
  journées         : 22  (Betschdorf exempt J9, J20 → 20 matchs)

SM2
  slug             : 67-04-4e-division-territoriale-masculins-32568
  ext_competitionId: 32568
  ext_pouleId      : 191193   (poule interne 239426, "D4TM67 PLE A")
  ics              : https://competition-calendar.ffhandball.fr/c-32568/s-1393.ics
  journées         : 22  (Betschdorf exempt J3, J7, J14, J18 → 18 matchs)

Club Betschdorf    : ext_structureId = 1393
Libellés d'équipe  : "BETSCHDORF SM1", "BETSCHDORF SM2"  (majuscules dans les données)

Page journée       : https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/{slug}/poule-{ext_pouleId}/journee-{N}/
Fiche match        : https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/{slug}/poule-{ext_pouleId}/rencontre-{ext_rencontreId}/
Feuille de match   : https://fdm.fdme.ffhandball.fr/{W}/{A}/{G}/{S}/{fdmCode}.pdf   (1 niveau de dossier par lettre du code)
```

⚠️ Ces valeurs sont **spécifiques à la saison 2026-2027**. Prévoir un point de configuration (ou une résolution automatique par recherche du club) au changement de saison — les slugs, `ext_pouleId` et ids de match seront tous différents.

### 5.6 Limites de cette étude

- **Un seul point de mesure dans le temps** (2026-08-23). L'estimation de fréquence de changement (§3.4) est déduite de la structure des données et des pratiques usuelles du championnat amateur, pas d'une observation longitudinale. Un scrape quotidien journalisé pendant 2-3 semaines validerait empiriquement l'hypothèse du batch nocturne.
- **L'URL du flux iCal est non documentée**, reconstruite par lecture d'un bundle JS versionné par hash. Elle fonctionne aujourd'hui ; elle n'est couverte par aucun engagement de stabilité. Prévoir un fallback vers le scraping HTML si l'ICS retourne 404.
- **L'API interne des applications mobiles FFHandball / FDME n'a pas été investiguée** — elle existe forcément, mais l'identifier demanderait d'intercepter le trafic d'une app, ce qui sortait du périmètre.
- **Le filtrage par équipe sur l'API `computeBlockAttributes` n'a pas pu être testé** (§2.5) : l'exécution a été bloquée par une restriction de mon environnement, que je n'ai pas contournée. Sans impact sur la recommandation retenue, qui n'utilise pas cette API.
- **API-Sports n'a pas pu être vérifiée en première main** (403 anti-bot sur la page de documentation). Le constat « ne couvre pas les championnats départementaux » repose sur la connaissance générale de ce type d'agrégateur et sur l'indication de la version précédente de cette note, **non sur une observation directe**. Sans conséquence pratique : une API payante pour du D4 départemental serait de toute façon hors sujet.
- **La question juridique n'est pas tranchée** (§5.4). C'est le seul vrai point ouvert du dossier.
- Aucune donnée n'a été extrapolée : tous les chiffres (20/3, 18/2, 22 journées, horodatages) proviennent de fetches réels effectués le 2026-08-23.

---

## Sources

Toutes les URLs ci-dessous ont été effectivement récupérées le **2026-08-23** (code HTTP indiqué).

**Pages de compétition (200)**
- https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-02-2e-division-territoriale-masculins-32548/
- https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-04-4e-division-territoriale-masculins-32568/
- https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-02-2e-division-territoriale-masculins-32548/poule-191123/journee-{1..22}/ (200, 22 pages)
- https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-04-4e-division-territoriale-masculins-32568/poule-191193/journee-{1..22}/ (200, 22 pages)
- https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-02-2e-division-territoriale-masculins-32548/poule-191123/rencontre-2659019/ (200 — fiche de match)
- https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-02-2e-division-territoriale-masculins-32548/poule-191123/equipe-2128600/ (**404** — pas de page « calendrier par équipe »)

**Flux iCal**
- https://competition-calendar.ffhandball.fr/c-32548/s-1393.ics (200, `text/calendar`, 2 897 o)
- https://competition-calendar.ffhandball.fr/c-32568/s-1393.ics (200, `text/calendar`, 2 182 o)
- https://competition-calendar.ffhandball.fr/s-1393.ics (**404**) · .../c-32548.ics (**404**) · .../robots.txt (**404**)

**Robots / légal**
- https://www.ffhandball.fr/robots.txt (200 — `Disallow:` vide)
- https://www.ffhandball.fr/sitemap_index.xml (200)
- https://www.ffhandball.fr/mentions-legales/ (200 — éditeur/hébergeur uniquement)
- https://www.ffhandball.fr/conditions-generales-dutilisation/ (200 — **clause de licence restrictive**)
- https://www.ffhandball.fr/politique-de-confidentialite/ (200) · https://www.ffhandball.fr/cgu/ (**404**)

**Bundles JS analysés (rétro-ingénierie de l'URL iCal)**
- https://www.ffhandball.fr/wp-content/plugins/smartfire-blocks-project-library/build/static/js/main.7f7e3e19.js
- https://www.ffhandball.fr/wp-content/plugins/smartfire-blocks-project-library/build/static/js/block-competitions---calendar-button.3f626b6e.chunk.js
- https://www.ffhandball.fr/wp-content/plugins/smartfire-blocks-project-library/build/static/js/1804.1cd7c522.chunk.js (**constructeur de l'URL `.ics`**)
- https://www.ffhandball.fr/wp-content/plugins/smartfire-wordpress-block-engine/frontend/frontend.js

**API / alternatives**
- https://www.ffhandball.fr/wp-json/ (200 — `"namespaces":[]`, `"routes":[]` → index vidé, mais routes existantes non listées)
- https://www.ffhandball.fr/wp-json/competitions/v1/computeBlockAttributes?block=competitions---rencontre-list&… (**200 — API interne fonctionnelle, réponse XOR/base64, déchiffrée et validée**)
- https://extraction.gesthand.net/ (200 — « GH Extraction », **connexion requise**)
- https://www.ffhandball.fr/vie-federale/documentation/ (200 — aucune API publique référencée)
- https://api.github.com/repos/KirianCaumes/Eventus (200 — plugin WordPress PHP, dernier push 2023-06-06, 0 star)
- https://api.github.com/repos/KirianCaumes/Eventus/branches/feature_new_ffhb-api (200)
- https://raw.githubusercontent.com/KirianCaumes/Eventus/feature_new_ffhb-api/admin/business/seeker.php (200 — **révèle l'URL de l'API interne**)
- https://raw.githubusercontent.com/KirianCaumes/Eventus/feature_new_ffhb-api/admin/business/decipher.php (200 — **algorithme de déchiffrement XOR + récupération du `data-cfk`**)
- https://api-sports.io/documentation/handball/v1 (**403** — non vérifiable en première main ; API tierce payante, compétitions majeures uniquement)
- https://www.ffhandball.fr/vos-outils/ · https://apps.apple.com/fr/app/ffhandball/id6450742223 · https://play.google.com/store/apps/details?id=fr.ffhandball.fdme (via WebSearch — aucune documentation d'API publique)

---

## Addendum (2026-09-06) : `poule.journees` porte déjà une fenêtre de date par journée

Recherché en préparation d'un ticket wayfinder sur la carte [Itération v3](https://github.com/ThomasGoetzmann/handball-asb/issues/142) : peut-on positionner un Match non daté à sa place dans la liste (ordre des journées FFHB) et, si possible, déduire une fenêtre de weekend probable avant que la FFHB ne fixe l'horaire exact ?

**Re-vérifié en direct le 2026-09-06** (`curl` + même extraction que §1.2, page SM1) : le champ `poule.journees` — déjà repéré en §1.2 mais dont **seule la longueur (`JourneeCount`) est aujourd'hui exploitée** par `FfhbHtmlParser.ParseRencontreList` (`src/HandballAsb.Scraper/Ffhb/FfhbHtmlParser.cs`) — porte en réalité, pour **chacune des 22 journées** (y compris celles dont aucun match n'est encore daté), une fenêtre `date_debut`/`date_fin` déjà fixée par la FFHB :

```json
// poule.journees (JSON imbriqué, décodé), 4 premières entrées sur 22 — SM1, observé 2026-09-06
[
  { "journee_numero": 1, "date_debut": "2026-09-11", "date_fin": "2026-09-13" },
  { "journee_numero": 2, "date_debut": "2026-09-18", "date_fin": "2026-09-20" },
  { "journee_numero": 3, "date_debut": "2026-09-25", "date_fin": "2026-09-27" },
  { "journee_numero": 4, "date_debut": "2026-10-02", "date_fin": "2026-10-04" }
]
```

Cadence hebdomadaire nette (vendredi→dimanche, +7 jours d'une journée à l'autre) sur ces 4 entrées. Par ailleurs, chaque `rencontre` porte déjà son propre `journeeNumero` (ex. `"journeeNumero": "1"`), lui aussi lu par le parseur mais non répercuté dans `FfhbRencontre`/`ScrapedMatch` ni en base (`match` n'a pas de colonne journée à ce jour).

**Conclusion :** la déduction d'une fenêtre de weekend pour un Match non encore daté **n'exige aucune inférence à construire** — c'est une donnée déjà servie par la FFHB elle-même, au niveau de la journée plutôt que du match, et actuellement jetée par le scraper. Il suffit de capturer `journeeNumero` (par Match) et `poule.journees[].date_debut/date_fin` (par journée/Compétition) pour disposer à la fois de l'ordre de tri et d'une fenêtre de date estimée. Reste à trancher (voir le ticket) : le modèle de stockage exact et si cette fenêtre doit être affichée à l'utilisateur ou seulement servir au tri.

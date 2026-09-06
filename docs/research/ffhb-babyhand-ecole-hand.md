# Structuration FFHB pour BabyHand / École de Hand (et catégories jeunes -11/-13/-18)

**Date de l'investigation :** 2026-09-06
**Méthode :** fetch HTTP direct (`curl`, User-Agent navigateur) des pages de compétition FFHB pour le Comité du Bas-Rhin et pour des catégories jeunes dans d'autres départements, du site du Comité du Bas-Rhin de Handball, complété par `WebSearch`/`WebFetch` pour localiser les pages pertinentes et extraire leur contenu. Sauf mention contraire, toutes les affirmations ci-dessous sont appuyées par une observation directe datée du **2026-09-06**. Le rapport antérieur `.scratch/presence-handball/research/scraping-ffhb.md` (2026-08-23) documente le scraping SM1/SM2 de Betschdorf ; ce document ne le duplique pas et suppose sa lecture pour le contexte technique (structure `smartfire-component`, flux iCal, etc.).

---

## Résumé exécutif

- **BabyHand et École de Hand (Bas-Rhin) : PAS de championnat FFHB individuel — confirmé par une source primaire officielle du Comité du Bas-Rhin.** La page `comitehandball67.fr/ecole-de-handball/` affirme explicitement : *« Tout au long de la saison, le Comité et les clubs organisent des **plateaux** et des **regroupements**. Pas de championnat formel, mais des tournois festifs sous forme de mini-matchs de **Hand à 4** [...] »*. Terminologie officielle confirmée à la source : **Plateau**, **Regroupement**, **Tournoi festif**, format de jeu **Hand à 4**.
- **-11 et -13 (masculins, Betschdorf) : ONT un calendrier FFHB structurellement identique à SM1/SM2 — vérifié par observation directe.** Les pages de compétition `67-11 -11 Ans Territoriale Masculins` et `67-10 -13 Ans Territoriale Masculins` existent, contiennent de vrais matchs Betschdorf (`ext_rencontreId`, journées, poules, `equipementId`), et le flux iCal `competition-calendar.ffhandball.fr/c-{id}/s-{structureId}.ics` **fonctionne à l'identique** de SM1/SM2 pour ces deux compétitions, avec de vrais événements Betschdorf. **L'hypothèse de travail du ticket ne se vérifie donc pas pour -11/-13 masculins à Betschdorf : ces catégories ne sont pas des plateaux, ce sont des championnats territoriaux classiques.**
- **-18 : une compétition FFHB dédiée existe aussi** (`67-05 Moins De 18 Territoriale Masculins Inter Dep`, retrouvée pour la saison 2024-2025), avec une URL/un titre suivant exactement le même schéma que SM1/SM2/-11/-13. **Non vérifiée par fetch direct de son contenu** (seulement son existence via une recherche) — probable mais pas confirmée avec le même niveau de certitude que -11/-13.
- **Nuance importante : le système FFHB *sait* représenter un plateau.** Dans d'autres départements (Vendée, Loire-Atlantique), FFHB publie bel et bien des pages de compétition « École de Hand » — mais leur `poule` porte un nom explicite de plateau (`TOURNOI A LA CHAIZE`, `TOURNOI 5 MIXTE`) et regroupe plusieurs `rencontres` qui partagent **la même date et le même lieu** (`equipementId`) — la signature technique d'un plateau, pas d'un calendrier hebdomadaire un contre un. **Aucune page équivalente n'a été trouvée pour le Bas-Rhin (67)** malgré plusieurs recherches ciblées — cohérent avec la déclaration du Comité 67 (« pas de championnat formel »), mais non confirmé par un test d'absence direct (404), faute d'avoir localisé une URL/un identifiant candidat à tester.
- **-11 filles** n'a pas été identifiée avec certitude comme compétition FFHB distincte pour Betschdorf/Bas-Rhin — seules les versions masculines (-11M, -13M) ont été vérifiées directement. Point non tranché.
- **Limite d'investigation notable :** le site historique `handball67.fr` (alternative à `comitehandball67.fr`) s'est révélé **totalement inaccessible** depuis cet environnement — `curl` (plusieurs User-Agents, HTTP/1.1 et HTTP/2, `--compressed`), `wget`, et l'outil `WebFetch` retournent tous un corps de réponse **vide (0 octet)** malgré un code `HTTP 200`. J'ai contourné la limite en utilisant le domaine `comitehandball67.fr`, qui lui a fonctionné normalement et a fourni les pages officielles BabyHand/École de Hand recherchées.

---

## Section 1 : Le Comité du Bas-Rhin — sites officiels et accessibilité

Deux domaines se réclament du Comité du Bas-Rhin de Handball (CD67HB) :

- **`handball67.fr`** — l'ancien site (guide du dirigeant 2016-2017 encore en ligne en PDF). **Inaccessible en pratique depuis cet environnement** : `curl -sS -A "Mozilla/5.0..." https://handball67.fr/` retourne `HTTP 200` mais `size=0` de façon reproductible, y compris en testant différents User-Agent, `--http1.1`, `--compressed`, et `wget`. `WebFetch` sur la même URL retourne également un contenu vide. Le certificat TLS est valide (`Let's Encrypt`, expire le 2026-10-02), donc ce n'est pas un problème de connectivité réseau générale — plus vraisemblablement un blocage ciblé (anti-bot, WAF) contre ce type de requête. **Documenté ici comme une limite de l'investigation, pas comme une conclusion sur le contenu du site.**
- **`comitehandball67.fr`** — un site plus récent, fonctionnel depuis cet environnement (`HTTP 200`, contenu HTML complet reçu à chaque requête). Page d'accueil : *« Accueil - Comité Du Bas-Rhin De Handball »*, avec des liens directs vers `/baby-handball/` et `/ecole-de-handball/`. **C'est la source utilisée pour la suite de cette investigation.**

Il n'a pas été déterminé lequel des deux domaines est le site « officiel actif » au sens de la communication du club — les deux répondent avec des certificats valides et se présentent comme le Comité du Bas-Rhin. `comitehandball67.fr` a l'avantage d'être accessible et de contenir du contenu récent (image `FFHB_LOGO_ECOLE_HAND_Q` uploadée en 2026-02 sur ce domaine).

**Sources :** `https://handball67.fr/` (200, corps vide, 2026-09-06) · `https://comitehandball67.fr/` (200, 225 264 o, 2026-09-06)

---

## Section 2 : BabyHand / École de Hand — confirmation directe qu'il n'y a pas de championnat individuel

### 2.1 Découpage par âge (source Comité du Bas-Rhin)

La page `https://comitehandball67.fr/ecole-de-handball/` (HTTP 200, 170 417 o) décrit l'École de Handball du Bas-Rhin en deux tranches d'âge :

> « L'École de Handball se décline généralement en deux univers :
> - **Le Baby-Hand (3-5 ans) :** Un univers imaginaire et ludique. Ici, on développe la motricité, l'équilibre et l'adresse à travers des parcours et des histoires, souvent en présence des parents.
> - **Les Premiers Pas / Moins de 9 ans (6-9 ans) :** On commence à manipuler le ballon plus sérieusement. On apprend à dribbler, à passer et à tirer, tout en découvrant les premières règles du jeu collectif. »

### 2.2 Le passage décisif — terminologie officielle « Plateau »

Sur la même page, section « 🎈 Les Rassemblements : Des moments forts » (citation verbatim extraite du HTML brut) :

> « Tout au long de la saison, le Comité et les clubs organisent des **plateaux** et des **regroupements**. Pas de championnat formel, mais des tournois festifs sous forme de mini-matchs de **Hand à 4** où l'on fête le handball autour d'un goûter convivial, une tradition forte de notre terroir alsacien ! »

**Ceci répond directement à la question du ticket #144 pour le Bas-Rhin :**
- Il n'y a **pas** de championnat / calendrier de matchs individuels pour BabyHand ni École de Hand.
- La structure réelle est celle de **« plateaux »** et **« regroupements »**, organisés par le Comité **et** les clubs, au format de jeu **« Hand à 4 »** (format officiel FFHB à 4 contre 4, terrain réduit 20×12 m — voir `https://doc.ffhandball.fr/fr/hand-a-4`).
- Aucune date ni lieu précis de plateau n'est publié sur cette page — cohérent avec une organisation communiquée par les clubs/le comité en direct plutôt que par un calendrier FFHB centralisé.

### 2.3 La page BabyHand dédiée est plus générique

`https://comitehandball67.fr/baby-handball/` (HTTP 200, 171 538 o) ne contient **aucune** occurrence de « plateau », « rassemblement », « tournoi » ou « festif » — elle décrit uniquement le déroulé pédagogique d'une séance type (échauffement, ateliers, retour au calme). La mention de « plateaux et regroupements » se trouve uniquement sur la page École de Hand (§2.2), qui semble englober BabyHand dans sa présentation par âge. **Il n'a pas été trouvé de calendrier ou de dates spécifiques pour BabyHand.**

**Sources :** `https://comitehandball67.fr/ecole-de-handball/` (200, 2026-09-06) · `https://comitehandball67.fr/baby-handball/` (200, 2026-09-06)

---

## Section 3 : -11 et -13 (masculins, Betschdorf) — un calendrier FFHB en tout point identique à SM1/SM2

**Découverte majeure : contrairement à l'hypothèse de travail du ticket, les catégories -11 et -13 masculines DE Betschdorf n'ont RIEN d'un plateau — ce sont des championnats territoriaux classiques**, avec la même architecture technique que SM1/SM2 documentée dans le rapport `scraping-ffhb.md`.

### 3.1 Pages de compétition observées directement

| Compétition | URL | HTTP | Taille |
|---|---|---|---|
| 67-11 -11 Ans Territoriale Masculins | `https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-11-11-ans-territoriale-masculins-32660/` | 200 | 649 595 o |
| 67-10 -13 Ans Territoriale Masculins | `https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-10-13-ans-territoriale-masculins-32574/` | 200 | 646 294 o |

Ces pages contiennent le même composant `<smartfire-component name='competitions---rencontre-list'>` que SM1/SM2, avec un JSON de structure identique. Extrait réel (`-11 Ans`, journée 1) :

```json
{
  "id": "2885121", "ext_rencontreId": "2666078",
  "date": "2026-09-26T14:45:00+02:00",
  "equipementId": "2025",
  "journeeNumero": "1",
  "equipe1Libelle": "HOCHFELDEN DETTWILLER -11M1",
  "equipe2Libelle": "BETSCHDORF -11M1"
}
```

**Observation notable :** Betschdorf aligne **deux équipes -11M** (`BETSCHDORF -11M1` et `BETSCHDORF -11M2`), réparties dans deux poules différentes (« 67-11M D1 PLE A HAUTE » et « 67-11M D2 PLE A BASSE »).

### 3.2 Le flux iCal fonctionne à l'identique, avec de vrais matchs Betschdorf

Le composant `competitions---calendar-button` de ces pages expose `ext_competitionId` (`32660` pour -11, `32574` pour -13) et le `ext_structureId` de Betschdorf (`1393`, identique à SM1/SM2). L'URL `competition-calendar.ffhandball.fr/c-{ext_competitionId}/s-{ext_structureId}.ics` a été **testée en direct et fonctionne** :

```
$ curl -o - "https://competition-calendar.ffhandball.fr/c-32660/s-1393.ics"
HTTP 200, Content-Type: text/calendar;charset=UTF-8, 7434 octets, 9 VEVENT
```

Extrait réel d'un `VEVENT` (identique en structure au flux SM1/SM2 documenté dans `scraping-ffhb.md` §2.3, y compris `LOCATION`/`GEO` résolus) :

```
BEGIN:VEVENT
UID:2885121
DTSTART;TZID=Europe/Paris:20260926T144500
DTEND;TZID=Europe/Paris:20260926T161500
SUMMARY:HOCHFELDEN DETTWILLER -11M1 vs BETSCHDORF -11M1
DESCRIPTION:67-11 -11 ANS TERRITORIALE MASCULINS - 67-11M D1 PLE A HAUTE - Journée 1
URL:https://www.ffhandball.fr/competitions/.../rencontre-2666078/
LOCATION:COMPLEXE SPORTIF DE HOCHFELDEN\, 1 \, RUE DES 4 VENTS 67270\, HOCHFELDEN
GEO:48.76108;7.56447
END:VEVENT
```

De même pour -13 : `https://competition-calendar.ffhandball.fr/c-32574/s-1393.ics` → `HTTP 200`, 4 358 octets, 5 `VEVENT`, incluant `BETSCHDORF -13M1 vs SELTZ -13M2`, etc.

**Conclusion de la section :** pour -11 et -13 masculins à Betschdorf, **aucune adaptation du concept `Compétition`/`Match` n'est nécessaire** — le pipeline de scraping déjà conçu pour SM1/SM2 (HTML pré-sérialisé + iCal, cf. `scraping-ffhb.md`) s'applique tel quel, avec un simple changement de `ext_competitionId`/slug de compétition.

### 3.3 -18 : compétition dédiée trouvée, non vérifiée en direct

Une recherche a fait remonter la page `67-05 Moins De 18 Territoriale Masculins Inter Dep` (`https://www.ffhandball.fr/competitions/saison-2024-2025-20/departemental/67-05-moins-de-18-territoriale-masculins-inter-dep-25796/poule-148270/`), avec un schéma d'URL identique à SM1/SM2/-11/-13. **Cette page n'a pas été fetchée/parsée directement** dans cette investigation (seul son titre/URL a été observé via un résultat de recherche, sur la saison 2024-2025 et non 2026-2027). Il est **probable** par analogie structurelle que -18 suive le même modèle que -11/-13, mais ce n'est **pas confirmé avec le même niveau de certitude**.

**Sources (fetch direct, 2026-09-06)**
- `https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-11-11-ans-territoriale-masculins-32660/` (200)
- `https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-10-13-ans-territoriale-masculins-32574/` (200)
- `https://competition-calendar.ffhandball.fr/c-32660/s-1393.ics` (200, text/calendar, 7 434 o)
- `https://competition-calendar.ffhandball.fr/c-32574/s-1393.ics` (200, text/calendar, 4 358 o)

**Source (via recherche uniquement, non fetchée)**
- `https://www.ffhandball.fr/competitions/saison-2024-2025-20/departemental/67-05-moins-de-18-territoriale-masculins-inter-dep-25796/poule-148270/`

---

## Section 4 : École de Hand ailleurs en France — le système FFHB sait modéliser un plateau

Une recherche large (hors Bas-Rhin, car aucune page équivalente n'a été trouvée pour le 67 — voir §4.3) a permis de localiser de vraies pages de compétition FFHB nommées « École de Hand » dans **d'autres départements**, ce qui éclaire la question de modélisation du ticket.

### 4.1 Observation directe — Vendée (comité 85)

`https://www.ffhandball.fr/competitions/saison-2025-2026-21/departemental/ecole-de-hand-non-competitif-6-7-ans-27948/poule-176232/` (HTTP 200, 648 734 o).

- Titre de page (`page-header`) : **« ECOLE DE HAND NON COMPETITIF (6-7 ANS) »**, sous-titre **« COMITE DE VENDEE »**.
- Le libellé de la `poule` (normalement le nom d'une poule de championnat classique, ex. « D2TM67 PLE A » pour SM1) est ici **« TOURNOI A LA CHAIZE »** — un nom de plateau, pas de poule.
- 10 `rencontres` sont listées, **toutes à la même date/heure** (`2025-12-06T13:30:00+01:00`) et **au même `equipementId`** (`6330`) — la signature technique exacte d'un plateau (plusieurs matchs joués le même jour, au même endroit, entre les équipes présentes).

### 4.2 Observation directe — Loire-Atlantique (comité 44)

`https://www.ffhandball.fr/competitions/saison-2025-2026-21/departemental/ecole-de-hand-mixte-44-29313/poule-174854/` (HTTP 200, 679 137 o).

- Titre : **« ECOLE DE HAND MIXTE - 44 »**, sous-titre **« COMITE DE LOIRE ATLANTIQUE »**.
- Libellé de poule : **« TOURNOI 5 MIXTE »**.
- 2 `rencontres`, même date (`2025-10-18T11:00:00+02:00`) et même `equipementId` (`1809`).

### 4.3 Absence d'équivalent trouvé pour le Bas-Rhin (67)

Plusieurs recherches ciblées (`site:ffhandball.fr departemental "67" "ecole-de-hand"`, variantes avec « baby », « moins de 9 ») n'ont fait remonter **aucune page « École de Hand » spécifique au Bas-Rhin**, alors que les mêmes types de recherche ont immédiatement trouvé les pages -11/-13 masculines du 67 (§3) et les pages École de Hand de Vendée/Loire-Atlantique. Deux lectures possibles, **non tranchées par cette investigation** :
1. Le Bas-Rhin ne publie effectivement pas ses plateaux École de Hand sur le système de compétition FFHB (cohérent avec la déclaration du comité, §2.2) — chaque comité départemental semble libre de choisir s'il déclare ses plateaux dans GestHand/FFHB ou non.
2. La page existe mais n'a simplement pas été indexée par le moteur de recherche utilisé, ou nécessiterait de connaître son identifiant numérique pour y accéder directement (le schéma d'URL des pages École de Hand ne suit pas le pattern `67-XX-...` utilisé par les championnats classiques, ce qui rend une recherche par motif d'URL inefficace).

**Je n'ai pas pu trancher cette question par un test d'absence direct** (par ex. un 404 confirmé sur une URL candidate), faute d'avoir trouvé un identifiant de compétition École de Hand pour le comité 97 (Bas-Rhin) à tester.

**Conclusion de la section :** le système FFHB (GestHand) **est techniquement capable** de représenter un plateau comme une « compétition » à page dédiée, où la « poule » = le plateau et chaque « rencontre » = un match individuel du plateau (même date, même lieu, pour tous les matchs d'un même plateau). **Mais rien n'indique que le Bas-Rhin utilise cette possibilité** pour son École de Hand — au contraire, le Comité 67 affirme lui-même ne pas avoir de « championnat formel » (§2.2), ce qui est cohérent avec une non-publication sur FFHB.

**Sources :**
- `https://www.ffhandball.fr/competitions/saison-2025-2026-21/departemental/ecole-de-hand-non-competitif-6-7-ans-27948/poule-176232/` (200, 2026-09-06)
- `https://www.ffhandball.fr/competitions/saison-2025-2026-21/departemental/ecole-de-hand-mixte-44-29313/poule-174854/` (200, 2026-09-06)

---

## Section 5 : Terminologie officielle FFHB pour les journées jeunes multi-clubs

| Terme | Source | Portée |
|---|---|---|
| **Plateau** | `comitehandball67.fr/ecole-de-handball/` | Comité du Bas-Rhin, spécifique BabyHand/École de Hand |
| **Regroupement** | `comitehandball67.fr/ecole-de-handball/` | Comité du Bas-Rhin, employé en synonyme/complément de « plateau » |
| **Tournoi festif** | `comitehandball67.fr/ecole-de-handball/` | Comité du Bas-Rhin |
| **Hand à 4** | `comitehandball67.fr/ecole-de-handball/` + `doc.ffhandball.fr/fr/hand-a-4` | Format de jeu officiel FFHB (4×4, terrain 20×12 m), pas spécifique au Bas-Rhin |
| **Plateau technique** / **Plateaux techniques** | PDF `comitenord-handball.fr/.../impositions-techniques-categorie-dage-20-21.pdf` (Comité Nord/59) | Autre comité départemental, catégorie -9 ans — confirme que « plateau » est un terme d'usage courant au niveau national des comités, pas une particularité alsacienne |
| **Tournoi** (nom de poule FFHB) | Pages École de Hand Vendée/Loire-Atlantique (§4) | Le mot « TOURNOI » apparaît littéralement dans le libellé de la `poule` FFHB elle-même |

**Je n'ai pas trouvé de définition formelle du terme « Plateau » dans un texte réglementaire national FFHB** (le « Règlement général des compétitions » national, `https://www.ffhandball.fr/wp-content/uploads/2023/06/doc_2023_15_reg_general_competitions_2023-24_VF.pdf`, n'a pas été dépouillé intégralement — seule sa présence a été confirmée par recherche, pas son contenu). La page « Autour de la compétition » de la Ligue Grand Est (`grandesthandball.fr/autour-de-la-competition/`) a été consultée et **ne contient aucune mention** de « plateau »/« festival »/« tournoi » liée aux jeunes catégories. **La terminologie ci-dessus est donc confirmée au niveau des comités départementaux (Bas-Rhin, Nord) et du site de ressources pédagogiques FFHB (`doc.ffhandball.fr`), pas au niveau d'un règlement nommant et définissant formellement « Plateau » comme objet réglementaire national.**

---

## Section 6 : Limites de cette investigation

- **`handball67.fr` totalement inaccessible** depuis cet environnement (curl multi-UA/HTTP version, wget, WebFetch → corps vide malgré `HTTP 200` systématique). Contourné via `comitehandball67.fr`, mais je n'ai pas pu croiser les deux sources ni vérifier si `handball67.fr` contient des informations complémentaires ou contradictoires (ex. un calendrier de plateaux que je n'aurais pas trouvé sur l'autre domaine).
- **Absence de page École de Hand FFHB pour le Bas-Rhin non confirmée par un test d'absence direct** (§4.3) — seulement par l'échec de plusieurs recherches, ce qui est une preuve plus faible qu'un 404 observé.
- **-18 masculins** : existence de la compétition confirmée seulement par titre/URL (recherche), pas par fetch/parsing direct du contenu ni vérification du flux iCal.
- **-11 filles** : non identifiée avec certitude comme compétition distincte pour Betschdorf/Bas-Rhin — seules les versions masculines (-11M, -13M) ont été vérifiées par observation directe. Le catalogue FFHB confirmé pour le Bas-Rhin contient des compétitions féminines (« Moins De 13 Territoriale Feminines », etc.) mais aucune « -11 » féminine spécifique n'a été localisée et vérifiée.
- **Contenu réglementaire national non dépouillé intégralement** : le PDF du règlement général des compétitions FFHB national a été localisé mais pas lu en entier — je n'ai donc pas de certitude sur la présence ou l'absence d'une définition formelle de « Plateau » dans ce texte précis.
- **Un seul point de mesure dans le temps** (2026-09-06), comme pour le rapport `scraping-ffhb.md` — aucune observation longitudinale des plateaux (par nature ponctuels et probablement peu ou pas publiés à l'avance sur FFHB).

---

## Sources

Toutes les URLs ci-dessous ont été effectivement récupérées le **2026-09-06** (code HTTP indiqué), sauf mention contraire.

**Comité du Bas-Rhin**
- https://handball67.fr/ (200, corps de réponse vide — voir §1/§6)
- https://comitehandball67.fr/ (200, 225 264 o)
- https://comitehandball67.fr/ecole-de-handball/ (200, 170 417 o — **source primaire de la terminologie « plateau »**)
- https://comitehandball67.fr/baby-handball/ (200, 171 538 o)

**Compétitions FFHB — Bas-Rhin (67), catégories jeunes**
- https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/o-comite-du-bas-rhin-97/ (200, 661 271 o — menu national des comités, pas de liste de compétitions départementales exploitable statiquement)
- https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-11-11-ans-territoriale-masculins-32660/ (200, 649 595 o)
- https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-10-13-ans-territoriale-masculins-32574/ (200, 646 294 o)
- https://www.ffhandball.fr/competitions/saison-2024-2025-20/departemental/67-05-moins-de-18-territoriale-masculins-inter-dep-25796/poule-148270/ (trouvée via recherche, non fetchée directement)

**Flux iCal — Bas-Rhin, catégories jeunes**
- https://competition-calendar.ffhandball.fr/c-32660/s-1393.ics (200, text/calendar, 7 434 o, 9 VEVENT — Betschdorf -11M1/-11M2)
- https://competition-calendar.ffhandball.fr/c-32574/s-1393.ics (200, text/calendar, 4 358 o, 5 VEVENT — Betschdorf -13M1)

**École de Hand — autres départements (comparaison, §4)**
- https://www.ffhandball.fr/competitions/saison-2025-2026-21/departemental/ecole-de-hand-non-competitif-6-7-ans-27948/poule-176232/ (200, 648 734 o — Comité de Vendée, poule « TOURNOI A LA CHAIZE »)
- https://www.ffhandball.fr/competitions/saison-2025-2026-21/departemental/ecole-de-hand-mixte-44-29313/poule-174854/ (200, 679 137 o — Comité de Loire-Atlantique, poule « TOURNOI 5 MIXTE »)

**Ressources FFHB nationales / terminologie**
- https://doc.ffhandball.fr/fr/ecole-de-hand (200, via WebFetch — description générale, pas de mention de plateau/tournoi)
- https://doc.ffhandball.fr/fr/hand-a-4 (200, via WebFetch — description du format Hand à 4)
- https://comitenord-handball.fr/wp-content/uploads/2020/11/impositions-techniques-categorie-dage-20-21.pdf (200, 473 836 o — PDF Comité Nord, occurrences de « Plateau technique » / « Plateaux techniques »)
- https://www.grandesthandball.fr/autour-de-la-competition/ (200, via WebFetch — aucune mention de plateau/festival/tournoi jeunes)
- https://www.ffhandball.fr/wp-content/uploads/2023/06/doc_2023_15_reg_general_competitions_2023-24_VF.pdf (localisée via recherche, non dépouillée intégralement)

**Club Betschdorf (contexte)**
- https://monclub.ffhandball.fr/clubs/betschdorf/ (200, 275 643 o — contenu générique de template FFHB, peu d'information spécifique au club)

# HandballAsb.Scraper

Programme console (issue [#23](https://github.com/ThomasGoetzmann/handball-asb/issues/23)) qui synchronise
les Matchs FFHB du club dans `public.match` —
voir les issues [#4](https://github.com/ThomasGoetzmann/handball-asb/issues/4) (sources, fréquence),
[#5](https://github.com/ThomasGoetzmann/handball-asb/issues/5) (risque CGU, minimisation) et
[#13](https://github.com/ThomasGoetzmann/handball-asb/issues/13) (pilotage par la table `competition`)
pour l'approche complète.

Exécution planifiée via GitHub Actions
([`.github/workflows/scraper-ffhb.yml`](../../.github/workflows/scraper-ffhb.yml), issue
[#24](https://github.com/ThomasGoetzmann/handball-asb/issues/24)) : cron hebdomadaire (jeudi
matin), plus lancement manuel (`workflow_dispatch`) au besoin. Plus simple que le rythme
quotidien/resserré à 6-12h envisagé dans l'issue #4 — écart assumé, pas un oubli : le filet de
sécurité (correction manuelle du Rdv par l'Entraîneur/Admin, issue #7) reste nécessaire de toute
façon pour un report tardif, et un lancement manuel couvre le cas où un rescrape est utile avant
un Match. À revoir si l'usage réel montre que l'hebdomadaire est trop espacé.

## Variables d'environnement

| Variable | Contenu |
| --- | --- |
| `SUPABASE_URL` | URL du projet Supabase. |
| `SUPABASE_SERVICE_ROLE_KEY` | Clé `service_role` (secret — bypasse la RLS, jamais commitée). |

Le nom du club (`BETSCHDORF`) et son `ext_structureId` FFHB (`1393`, stable quelle que soit la Compétition)
sont codés en dur dans `ScraperOptions.Betschdorf` — le Club n'a pas de table dédiée (CONTEXT.md),
inutile de les faire transiter par la configuration.

## Exécution locale

```
SUPABASE_URL=... SUPABASE_SERVICE_ROLE_KEY=... dotnet run --project src/HandballAsb.Scraper
```

Chaque ligne `competition` en base (`ffhb_url` non nul) est scrapée indépendamment ; l'échec de
l'une n'empêche pas les autres (voir la sortie console pour le détail).

## Effet d'une exécution répétée

Le scraper est un upsert par `ext_match_id` (clé FFHB) : relancer souvent ne duplique jamais un
Match, ça se contente de rafraîchir ceux qui ont changé côté FFHB (date, salle, adversaire) et
d'ajouter les nouveaux. Deux exceptions à ce resynchronisage :

- Un Match modifié à la main (`source = 'ffhb_modified_manually'`, issue #207) ou créé à la main
  (`source = 'manual'`, issue #7) n'est jamais écrasé, même si FFHB republie une version différente
  entretemps.
- Un Match déjà scrapé garde son `id` (donc les Rdv de présence qui le référencent restent valides)
  même quand ses autres colonnes sont mises à jour.

Sans effet de bord ailleurs : aucune autre table n'est touchée, et il n'y a rien à nettoyer entre
deux exécutions.

## Limites connues (acceptées en v1)

- Un Match qui n'existerait que dans le flux iCal (ex. un match à rejouer, `rematchDispo`) sans
  encore apparaître dans le scraping HTML n'est pas découvert — cas rare, à corriger le cas échéant
  via un Rdv manuel (issue #7, ticket #27).
- Le filtrage par nom de club (`ScraperOptions.ClubName`) ne distingue pas les Compétitions entre
  elles : un derby opposant deux Équipes du même club dans la même poule (Coupe hypothétique) ne
  serait pas correctement attribué. Non pertinent pour SM1/SM2 en v1 (une seule Équipe du club par poule).
- `ext_match_id` n'est pas scopé par saison FFHB (`ext_saison_id`) — accepté tant qu'une seule
  saison est active à la fois (research §4).

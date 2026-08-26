# HandballAsb.Scraper

Programme console (issue [#23](https://github.com/ThomasGoetzmann/handball-asb/issues/23)) qui synchronise
les Matchs FFHB du club dans `public.match` —
voir [spec technique §6](../../docs/spec-technique-v1.md#6-scraping-ffhb-et-modèle-matchcompétition)
pour l'approche complète (sources, fréquence, minimisation).

Exécution planifiée via GitHub Actions : hors scope de ce projet, voir issue [#24](https://github.com/ThomasGoetzmann/handball-asb/issues/24).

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

## Limites connues (acceptées en v1)

- Un Match qui n'existerait que dans le flux iCal (ex. un match à rejouer, `rematchDispo`) sans
  encore apparaître dans le scraping HTML n'est pas découvert — cas rare, à corriger le cas échéant
  via un Rdv manuel (spec §3.2, ticket #27).
- Le filtrage par nom de club (`ScraperOptions.ClubName`) ne distingue pas les Compétitions entre
  elles : un derby opposant deux Équipes du même club dans la même poule (Coupe hypothétique) ne
  serait pas correctement attribué. Non pertinent pour SM1/SM2 en v1 (une seule Équipe du club par poule).
- `ext_match_id` n'est pas scopé par saison FFHB (`ext_saison_id`) — accepté tant qu'une seule
  saison est active à la fois (research §4).

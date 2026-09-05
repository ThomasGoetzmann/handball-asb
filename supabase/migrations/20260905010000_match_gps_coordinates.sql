-- GPS FFHB pour le lien Maps d'un Match (issue #113) : champ GEO du flux iCal, propagé par le
-- scraper. Nullable, jamais renseigné pour un Match source=manual (pas de coordonnées par défaut
-- codées en dur, le fallback texte sur `location` suffit).
alter table public.match
  add column location_lat double precision,
  add column location_lon double precision;

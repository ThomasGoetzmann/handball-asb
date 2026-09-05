-- Suivi des exécutions du scraper FFHB (issue #120) : permet d'afficher "dernière mise à jour
-- réussie" sur la page Administration sans dépendre de l'API GitHub Actions — cohérent avec le
-- reste du projet, où Postgres reste la seule source de vérité côté app.
--
-- match_count = nombre de Matchs réécrits (le scraper rejoue tout à chaque run, sans diff — voir
-- ScraperRunner) : quasi toujours > 0 pour une Compétition saine, pas un vrai compteur de
-- changements.
create table public.scraper_run (
  id uuid primary key default gen_random_uuid(),
  ran_at timestamptz not null default now(),
  success boolean not null,
  match_count integer not null
);

alter table public.scraper_run enable row level security;

-- Lecture réservée à l'Admin (page Administration, issue #120). Pas de policy d'écriture : seul
-- le scraper (service_role, bypass RLS) y insère.
create policy "scraper_run_select_admin" on public.scraper_run
  for select to authenticated
  using (public.is_admin());

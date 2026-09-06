-- Journée FFHB (issue #158, CONTEXT.md §Journée) : numéro de journée et fenêtre de dates estimée
-- d'un Match FFHB pas encore daté, dénormalisés depuis le JSON scrapé (poule.journees +
-- rencontre.journeeNumero, research addendum 2026-09-06). Nullable, renseigné uniquement pour
-- source='ffhb_scraping' — jamais pour le Tournoi (source=manual).
alter table public.match
  add column journee_numero integer,
  add column estimated_window_start date,
  add column estimated_window_end date;

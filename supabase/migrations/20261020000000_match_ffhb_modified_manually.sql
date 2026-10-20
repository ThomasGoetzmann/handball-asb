-- Match FFHB modifié (issue #207, CONTEXT.md) : un Match scrapé puis modifié à la main passe en
-- `ffhb_modified_manually` au lieu de `manual`, réservé au Match créé à la main.
-- La RLS `match_delete_coach_manual` (source = 'manual') le rend donc non supprimable, sans changement.
alter table public.match drop constraint match_source_check;
alter table public.match add constraint match_source_check
  check (source in ('ffhb_scraping', 'ffhb_modified_manually', 'manual'));

-- Matchs déjà modifiés sous l'ancienne règle (aucun en prod au 20/10/2026).
-- Les Matchs de démo `seed-%` restent des Matchs créés à la main.
update public.match
set source = 'ffhb_modified_manually'
where source = 'manual'
  and ext_match_id is not null
  and ext_match_id not like 'seed-%';

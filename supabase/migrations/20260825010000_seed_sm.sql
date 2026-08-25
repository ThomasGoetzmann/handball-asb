-- Seed data : Équipe SM, Compétitions SM1/SM2, Créneau récurrent.
-- Ticket : https://github.com/ThomasGoetzmann/handball-asb/issues/18
-- Référence : docs/spec-technique-v1.md §3, §6.3 (gestion de `competition`
-- strictement manuelle, jamais via l'app).
--
-- Migration additive uniquement (spec §8) : ne jamais modifier ce fichier une
-- fois appliqué en prod, ajouter une nouvelle migration à la place.
--
-- Convention : cette migration est prévue pour être collée dans le SQL
-- Editor du dashboard Supabase (voir 20260825000000_init_schema.sql).

-- `team` — une seule Équipe en v1 (spec §1 : club unique, Équipe Senior
-- unique, modèle prévu pour en accueillir d'autres plus tard).
insert into public.team (name)
values ('SM');

-- `competition` — les deux compétitions FFHB dans lesquelles SM est
-- engagée cette saison. URLs de référence : carte wayfinder #1, section
-- Notes ("Pages FFHB de référence pour le scraping").
insert into public.competition (team_id, label, ffhb_url)
select id, 'SM1', 'https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-02-2e-division-territoriale-masculins-32548/'
from public.team where name = 'SM';

insert into public.competition (team_id, label, ffhb_url)
select id, 'SM2', 'https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-04-4e-division-territoriale-masculins-32568/'
from public.team where name = 'SM';

-- `recurring_slot` — créneau hebdomadaire mardi + jeudi 20h00-22h00 (heure
-- locale Europe/Paris), commun à toute l'Équipe. weekday selon EXTRACT(DOW)
-- (0 = dimanche) : mardi = 2, jeudi = 4.
insert into public.recurring_slot (team_id, weekday, start_time, end_time)
select id, 2, time '20:00', time '22:00'
from public.team where name = 'SM';

insert into public.recurring_slot (team_id, weekday, start_time, end_time)
select id, 4, time '20:00', time '22:00'
from public.team where name = 'SM';

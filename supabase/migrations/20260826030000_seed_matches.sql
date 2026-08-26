-- Seed de Matchs (données manuelles, pas encore le scraper — issue #22).
-- Ticket : https://github.com/ThomasGoetzmann/handball-asb/issues/22
-- Référence : docs/spec-technique-v1.md §7.1.
--
-- Migration additive uniquement (spec §8). Dates relatives à current_date pour rester
-- "à venir" quel que soit le moment où cette migration est appliquée/relue.
-- `at time zone 'Europe/Paris'` : les heures saisies ci-dessous sont des heures locales
-- Paris (comme recurring_slot.start_time), à convertir en UTC pour starts_at (timestamptz),
-- même règle que TrainingService.ParisToUtc côté application.
-- ext_match_id volontairement renseigné ('seed-*', jamais réutilisé par le scraper FFHB,
-- qui génère ses propres ext_rencontreId) pour respecter la contrainte unique sans collision.

insert into public.match (team_id, competition_id, starts_at, opponent, is_home, location, ext_match_id, source)
select t.id, c.id, (current_date + interval '6 days' + time '20:30') at time zone 'Europe/Paris', 'HBC Rhenan', true,
       'Complexe sportif, Rue des Sports, 67660 Betschdorf', 'seed-1', 'manual'
from public.team t
join public.competition c on c.team_id = t.id
where t.name = 'SM' and c.label = 'SM1';

insert into public.match (team_id, competition_id, starts_at, opponent, is_home, location, ext_match_id, source)
select t.id, c.id, (current_date + interval '13 days' + time '15:00') at time zone 'Europe/Paris', 'ASL Schweighouse', false,
       'Salle des sports, 3 Rue du Stade, 67590 Schweighouse-sur-Moder', 'seed-2', 'manual'
from public.team t
join public.competition c on c.team_id = t.id
where t.name = 'SM' and c.label = 'SM1';

insert into public.match (team_id, competition_id, starts_at, opponent, is_home, location, ext_match_id, source)
select t.id, c.id, (current_date + interval '9 days' + time '18:00') at time zone 'Europe/Paris', 'Vosges du Nord', false,
       'Gymnase intercommunal, 1 Rue de la Forêt, 67110 Niederbronn-les-Bains', 'seed-3', 'manual'
from public.team t
join public.competition c on c.team_id = t.id
where t.name = 'SM' and c.label = 'SM2';

-- Match pas encore daté (cas majoritaire en début de saison, CONTEXT.md) : pas encore un Rdv, pas
-- de Réponses sollicitées, affiché à part sous les Matchs datés (spec §7.1).
insert into public.match (team_id, competition_id, starts_at, opponent, is_home, location, ext_match_id, source)
select t.id, c.id, null, 'AS Soufflenheim', null, null, 'seed-4', 'manual'
from public.team t
join public.competition c on c.team_id = t.id
where t.name = 'SM' and c.label = 'SM2';

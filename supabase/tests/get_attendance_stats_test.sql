-- Taux de présence agrégé en base (écran Statistiques), seule implémentation de la règle
-- (l'ancien calcul C# a été retiré) — Entraînements/Matchs passés de la Saison (annulés exclus), Sélections
-- par Compétition sur la Saison entière, Joueurs actifs uniquement. Les dates sont relatives au
-- début de la Saison courante (1er juillet UTC) ; fragile seulement le 1er juillet lui-même.
begin;
select plan(9);

create temp table params as
select make_timestamptz(
  (extract(year from now() at time zone 'UTC')::int - case when extract(month from now() at time zone 'UTC') >= 7 then 0 else 1 end),
  7, 1, 0, 0, 0, 'UTC') as season_start;
grant select on params to authenticated;

insert into auth.users (id) values
  ('00000000-0000-0000-0000-0000000000f0'), -- coach (lecteur des stats)
  ('00000000-0000-0000-0000-0000000000f1'), -- joueur P1
  ('00000000-0000-0000-0000-0000000000f2'), -- joueur P2
  ('00000000-0000-0000-0000-0000000000f3'), -- ancien joueur (Adhésion terminée)
  ('00000000-0000-0000-0000-0000000000f4'); -- joueur de l'Équipe T (sans Match créé à la main)

insert into public."user" (id, display_name) values
  ('00000000-0000-0000-0000-0000000000f0', 'Coach S'),
  ('00000000-0000-0000-0000-0000000000f1', 'Alice S'),
  ('00000000-0000-0000-0000-0000000000f2', 'Bob S'),
  ('00000000-0000-0000-0000-0000000000f3', 'Ancien S'),
  ('00000000-0000-0000-0000-0000000000f4', 'Chloe T');

insert into public.team (id, name) values
  ('10000000-0000-0000-0000-0000000000f1', 'Equipe S'),
  ('10000000-0000-0000-0000-0000000000f2', 'Equipe T');

insert into public.competition (id, team_id, label) values
  ('20000000-0000-0000-0000-0000000000f1', '10000000-0000-0000-0000-0000000000f1', 'Equipe S1'),
  ('20000000-0000-0000-0000-0000000000f2', '10000000-0000-0000-0000-0000000000f1', 'Coupe S'),
  ('20000000-0000-0000-0000-0000000000f3', '10000000-0000-0000-0000-0000000000f1', 'Sans match'),
  ('20000000-0000-0000-0000-0000000000f4', '10000000-0000-0000-0000-0000000000f1', 'Tournoi S'),
  ('20000000-0000-0000-0000-0000000000f5', '10000000-0000-0000-0000-0000000000f2', 'Equipe T1');

insert into public.membership (user_id, team_id, role_id)
select u.id, '10000000-0000-0000-0000-0000000000f1', r.id
from (values ('00000000-0000-0000-0000-0000000000f1'::uuid), ('00000000-0000-0000-0000-0000000000f2')) u(id),
     public.role r where r.name = 'player';
insert into public.membership (user_id, team_id, role_id, end_date)
select '00000000-0000-0000-0000-0000000000f3', '10000000-0000-0000-0000-0000000000f1', id, current_date
from public.role where name = 'player';
insert into public.membership (user_id, team_id, role_id)
select '00000000-0000-0000-0000-0000000000f0', t.id, r.id
from (values ('10000000-0000-0000-0000-0000000000f1'::uuid), ('10000000-0000-0000-0000-0000000000f2')) t(id),
     public.role r where r.name = 'coach';
insert into public.membership (user_id, team_id, role_id)
select '00000000-0000-0000-0000-0000000000f4', '10000000-0000-0000-0000-0000000000f2', id
from public.role where name = 'player';

-- Entraînements : T1 (début de Saison), T2/T3 (J+2), T4 futur, T5 annulé.
insert into public.training (id, team_id, starts_at, ends_at, source, cancelled)
select v.id::uuid, '10000000-0000-0000-0000-0000000000f1', v.s, v.s + interval '1 hour', 'manual', v.c
from params, lateral (values
  ('30000000-0000-0000-0000-0000000000f1', params.season_start + interval '1 hour', false),
  ('30000000-0000-0000-0000-0000000000f2', params.season_start + interval '2 days', false),
  ('30000000-0000-0000-0000-0000000000f3', params.season_start + interval '2 days 2 hours', false),
  ('30000000-0000-0000-0000-0000000000f4', now() + interval '2 days', false),
  ('30000000-0000-0000-0000-0000000000f5', params.season_start + interval '3 days', true)
) v(id, s, c);

-- Matchs FFHB : M1 passé S1, M2 futur S1, M3 sans date S1, M4 annulé S1, M5 passé Coupe, M6 Saison précédente.
insert into public.match (id, team_id, competition_id, starts_at, opponent, source, cancelled)
select v.id::uuid, '10000000-0000-0000-0000-0000000000f1', v.comp::uuid, v.s, 'Adv', 'ffhb_scraping', v.c
from params, lateral (values
  ('40000000-0000-0000-0000-0000000000f1', '20000000-0000-0000-0000-0000000000f1', params.season_start + interval '3 days', false),
  ('40000000-0000-0000-0000-0000000000f2', '20000000-0000-0000-0000-0000000000f1', now() + interval '3 days', false),
  ('40000000-0000-0000-0000-0000000000f3', '20000000-0000-0000-0000-0000000000f1', null::timestamptz, false),
  ('40000000-0000-0000-0000-0000000000f4', '20000000-0000-0000-0000-0000000000f1', params.season_start + interval '4 days', true),
  ('40000000-0000-0000-0000-0000000000f5', '20000000-0000-0000-0000-0000000000f2', params.season_start + interval '5 days', false),
  ('40000000-0000-0000-0000-0000000000f6', '20000000-0000-0000-0000-0000000000f1', params.season_start - interval '1 day', false)
) v(id, comp, s, c);

-- Futurs pour ne pas toucher à la Fiabilité : M7 FFHB modifié S1, M8 créé à la main dans S1,
-- M9 Tournoi sans date (Compétition entièrement manuelle), M10 créé à la main annulé. M11 FFHB de l'Équipe T.
insert into public.match (id, team_id, competition_id, starts_at, opponent, source, cancelled)
select v.id::uuid, v.team::uuid, v.comp::uuid, v.s, 'Adv', v.src, v.c
from (values
  ('40000000-0000-0000-0000-0000000000f7', '10000000-0000-0000-0000-0000000000f1', '20000000-0000-0000-0000-0000000000f1', now() + interval '4 days', 'ffhb_modified_manually', false),
  ('40000000-0000-0000-0000-0000000000f8', '10000000-0000-0000-0000-0000000000f1', '20000000-0000-0000-0000-0000000000f1', now() + interval '5 days', 'manual', false),
  ('40000000-0000-0000-0000-0000000000f9', '10000000-0000-0000-0000-0000000000f1', '20000000-0000-0000-0000-0000000000f4', null::timestamptz, 'manual', false),
  ('40000000-0000-0000-0000-0000000000fa', '10000000-0000-0000-0000-0000000000f1', '20000000-0000-0000-0000-0000000000f1', now() + interval '6 days', 'manual', true),
  ('40000000-0000-0000-0000-0000000000fb', '10000000-0000-0000-0000-0000000000f2', '20000000-0000-0000-0000-0000000000f5', now() + interval '4 days', 'ffhb_scraping', false)
) v(id, team, comp, s, src, c);

-- Alice : Présent T1/T2, Absent T3, Présent M1/M7/M8 (sélectionnée), futur M2. Bob : Présent T1, Présent M5 (sélectionné).
insert into public.response (id, user_id, training_id, match_id, value) values
  ('50000000-0000-0000-0000-0000000000a1', '00000000-0000-0000-0000-0000000000f1', '30000000-0000-0000-0000-0000000000f1', null, 'present'),
  ('50000000-0000-0000-0000-0000000000a2', '00000000-0000-0000-0000-0000000000f1', '30000000-0000-0000-0000-0000000000f2', null, 'present'),
  ('50000000-0000-0000-0000-0000000000a3', '00000000-0000-0000-0000-0000000000f1', '30000000-0000-0000-0000-0000000000f3', null, 'absent'),
  ('50000000-0000-0000-0000-0000000000a4', '00000000-0000-0000-0000-0000000000f1', null, '40000000-0000-0000-0000-0000000000f1', 'present'),
  ('50000000-0000-0000-0000-0000000000a5', '00000000-0000-0000-0000-0000000000f1', null, '40000000-0000-0000-0000-0000000000f2', 'present'),
  ('50000000-0000-0000-0000-0000000000a7', '00000000-0000-0000-0000-0000000000f1', null, '40000000-0000-0000-0000-0000000000f7', 'present'),
  ('50000000-0000-0000-0000-0000000000a8', '00000000-0000-0000-0000-0000000000f1', null, '40000000-0000-0000-0000-0000000000f8', 'present'),
  ('50000000-0000-0000-0000-0000000000b1', '00000000-0000-0000-0000-0000000000f2', '30000000-0000-0000-0000-0000000000f1', null, 'present'),
  ('50000000-0000-0000-0000-0000000000b2', '00000000-0000-0000-0000-0000000000f2', null, '40000000-0000-0000-0000-0000000000f5', 'present'),
  ('50000000-0000-0000-0000-0000000000c1', '00000000-0000-0000-0000-0000000000f3', '30000000-0000-0000-0000-0000000000f1', null, 'present');

insert into public.match_selection (response_id, selected_by) values
  ('50000000-0000-0000-0000-0000000000a4', '00000000-0000-0000-0000-0000000000f0'),
  ('50000000-0000-0000-0000-0000000000a7', '00000000-0000-0000-0000-0000000000f0'),
  ('50000000-0000-0000-0000-0000000000a8', '00000000-0000-0000-0000-0000000000f0'),
  ('50000000-0000-0000-0000-0000000000b2', '00000000-0000-0000-0000-0000000000f0');

set local role authenticated;
set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000000f0';

select is(
  (select array_agg(display_name order by display_name) from public.get_attendance_stats('10000000-0000-0000-0000-0000000000f1')),
  array['Alice S', 'Bob S'],
  'Une ligne par Joueur actif (Adhésion terminée et Entraîneur exclus), triées par nom'
);

select results_eq(
  $$ select present_training_count, total_training_count, responded_rdv_count, total_rdv_count
     from public.get_attendance_stats('10000000-0000-0000-0000-0000000000f1') where display_name = 'Alice S' $$,
  $$ values (2, 3, 4, 5) $$,
  'Alice : 2 Présent / 3 Entraînements passés non annulés ; a répondu à 4 des 5 Rdv passés (3 Entraînements + M1 ; M2 futur ignoré)'
);

select results_eq(
  $$ select selections from public.get_attendance_stats('10000000-0000-0000-0000-0000000000f1') where display_name = 'Alice S' $$,
  $$ values ('[
    {"competition_id": "20000000-0000-0000-0000-0000000000f1", "label": "Equipe S1", "selection_count": 2, "known_match_count": 4},
    {"competition_id": "20000000-0000-0000-0000-0000000000f2", "label": "Coupe S", "selection_count": 0, "known_match_count": 1}
  ]'::jsonb) $$,
  'Sélections par Compétition : S1 (Championnat de l''Équipe) avant Coupe ; Matchs connus = datés ou non, hors annulés/Saison précédente ; Match FFHB modifié compté dans S1, Match créé à la main jamais ; Compétition sans Match connu (ou Tournois seulement) absente'
);

select results_eq(
  $$ select present_training_count, responded_rdv_count, (selections->1->>'selection_count')::int
     from public.get_attendance_stats('10000000-0000-0000-0000-0000000000f1') where display_name = 'Bob S' $$,
  $$ values (1, 2, 1) $$,
  'Bob : Présent T1, a répondu à T1 + M5, 1 Sélection en Coupe'
);

select results_eq(
  $$ select total_training_count, present_training_count, responded_rdv_count, total_rdv_count,
            (selections->0->>'selection_count')::int, (selections->0->>'known_match_count')::int
     from public.get_attendance_stats('10000000-0000-0000-0000-0000000000f1', (select (season_start + interval '1 day')::date from params))
     where display_name = 'Alice S' $$,
  $$ values (2, 1, 3, 4, 2, 4) $$,
  'Mois de départ après T1 : seuls T2/T3/M1/M5 comptent (Rdv passés), mais les Sélections restent sur la Saison entière'
);

select is(
  (select total_training_count from public.get_attendance_stats('10000000-0000-0000-0000-0000000000f1', (select (season_start - interval '1 year')::date from params)) limit 1),
  3,
  'Un Mois de départ antérieur à la Saison est ramené au début de la Saison courante'
);

select results_eq(
  $$ select other_selections from public.get_attendance_stats('10000000-0000-0000-0000-0000000000f1') where display_name = 'Alice S' $$,
  $$ values ('{"selection_count": 1, "known_match_count": 2}'::jsonb) $$,
  'Autre : Alice sélectionnée sur M8 ; Matchs créés à la main connus = M8 (dans S1) + M9 (Tournoi sans date), M10 annulé exclu'
);

select results_eq(
  $$ select other_selections from public.get_attendance_stats('10000000-0000-0000-0000-0000000000f1') where display_name = 'Bob S' $$,
  $$ values ('{"selection_count": 0, "known_match_count": 2}'::jsonb) $$,
  'Autre : Bob jamais sélectionné sur un Match créé à la main, 0/2'
);

select is(
  (select other_selections from public.get_attendance_stats('10000000-0000-0000-0000-0000000000f2') where display_name = 'Chloe T'),
  null::jsonb,
  'Autre absent (null) quand l''Équipe n''a aucun Match créé à la main sur la Saison'
);

reset role;
select * from finish();
rollback;

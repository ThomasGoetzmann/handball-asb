-- Policies fusionnées par 20261116000200_advisors_rls_policies.sql (advisor 8) :
-- chaque branche de l'ancien OR reste couverte.
-- La lecture de `team` et les branches manual/auto_slot de training sont déjà dans rbac_rls_non_regression_test.sql.
begin;
select plan(14);

-- ── Fixtures ────────────────────────────────────────────────────────────

insert into auth.users (id) values
  ('00000000-0000-0000-0000-0000000000e1'), -- player_e (Joueur, Équipe E)
  ('00000000-0000-0000-0000-0000000000e2'), -- coach_e (Entraîneur, Équipe E)
  ('00000000-0000-0000-0000-0000000000e3'), -- admin_g (Admin, global)
  ('00000000-0000-0000-0000-0000000000e4'); -- no_role (aucun Rôle nulle part)

insert into public."user" (id, display_name) values
  ('00000000-0000-0000-0000-0000000000e1', 'Player E'),
  ('00000000-0000-0000-0000-0000000000e2', 'Coach E'),
  ('00000000-0000-0000-0000-0000000000e3', 'Admin G'),
  ('00000000-0000-0000-0000-0000000000e4', 'No Role');

insert into public.team (id, name) values
  ('10000000-0000-0000-0000-00000000000e', 'Equipe E'),
  ('10000000-0000-0000-0000-00000000000f', 'Equipe F');

insert into public.membership (user_id, team_id, role_id)
select '00000000-0000-0000-0000-0000000000e1', '10000000-0000-0000-0000-00000000000e', id from public.role where name = 'player';
insert into public.membership (user_id, team_id, role_id)
select '00000000-0000-0000-0000-0000000000e2', '10000000-0000-0000-0000-00000000000e', id from public.role where name = 'coach';

insert into public.user_role (user_id, role_id)
select '00000000-0000-0000-0000-0000000000e3', id from public.role where name = 'admin';

insert into public.competition (id, team_id, label)
values ('20000000-0000-0000-0000-00000000000e', '10000000-0000-0000-0000-00000000000e', 'Comp E');

insert into public.match (id, team_id, competition_id, starts_at, source)
values ('30000000-0000-0000-0000-00000000000e', '10000000-0000-0000-0000-00000000000e', '20000000-0000-0000-0000-00000000000e', now() + interval '7 days', 'manual');

insert into public.recurring_slot (id, team_id, weekday, start_time, end_time) values
  ('60000000-0000-0000-0000-00000000000e', '10000000-0000-0000-0000-00000000000e', 2, '18:00', '20:00'),
  ('60000000-0000-0000-0000-00000000000f', '10000000-0000-0000-0000-00000000000f', 4, '18:00', '20:00');

-- ── 1. `match` et `competition` : lisibles par tout authenticated (écran Calendrier, issue #190) ──

set local role authenticated;
set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000000e4';
select is(
  (select count(*)::int from match where id = '30000000-0000-0000-0000-00000000000e'),
  1,
  'Sans Rôle : voit le Match d''une Équipe dont il n''est pas Adhérent'
);
select is(
  (select count(*)::int from competition where id = '20000000-0000-0000-0000-00000000000e'),
  1,
  'Sans Rôle : voit la Compétition d''une Équipe dont il n''est pas Adhérent'
);

-- ── 2. `recurring_slot` : lecture Adhérent ou voir_statistiques, écriture gerer_rdv ──

select is(
  (select count(*)::int from recurring_slot where id in ('60000000-0000-0000-0000-00000000000e', '60000000-0000-0000-0000-00000000000f')),
  0,
  'Sans Rôle : ne voit aucun Créneau récurrent'
);

set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000000e1';
select results_eq(
  $$select id from recurring_slot where id in ('60000000-0000-0000-0000-00000000000e', '60000000-0000-0000-0000-00000000000f')$$,
  $$values ('60000000-0000-0000-0000-00000000000e'::uuid)$$,
  'Joueur E : voit uniquement les Créneaux récurrents de son Équipe'
);

set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000000e3';
select is(
  (select count(*)::int from recurring_slot where id in ('60000000-0000-0000-0000-00000000000e', '60000000-0000-0000-0000-00000000000f')),
  2,
  'Admin : voit les Créneaux récurrents de toutes les Équipes (voir_statistiques global)'
);

set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000000e1';
select throws_like(
  $$insert into recurring_slot (team_id, weekday, start_time, end_time) values ('10000000-0000-0000-0000-00000000000e', 3, '18:00', '20:00')$$,
  '%row-level security%',
  'Joueur E : ne peut PAS créer de Créneau récurrent (pas gerer_rdv)'
);
select is_empty(
  $$update recurring_slot set weekday = 5 where id = '60000000-0000-0000-0000-00000000000e' returning id$$,
  'Joueur E : ne peut PAS modifier un Créneau récurrent (pas gerer_rdv)'
);
select is_empty(
  $$delete from recurring_slot where id = '60000000-0000-0000-0000-00000000000e' returning id$$,
  'Joueur E : ne peut PAS supprimer un Créneau récurrent (pas gerer_rdv)'
);

set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000000e2';
select lives_ok(
  $$insert into recurring_slot (team_id, weekday, start_time, end_time) values ('10000000-0000-0000-0000-00000000000e', 3, '18:00', '20:00')$$,
  'Entraîneur E : peut créer un Créneau récurrent sur son Équipe (gerer_rdv)'
);
select throws_like(
  $$insert into recurring_slot (team_id, weekday, start_time, end_time) values ('10000000-0000-0000-0000-00000000000f', 3, '18:00', '20:00')$$,
  '%row-level security%',
  'Entraîneur E : ne peut PAS créer de Créneau récurrent sur une autre Équipe'
);
select isnt_empty(
  $$update recurring_slot set weekday = 5 where id = '60000000-0000-0000-0000-00000000000e' returning id$$,
  'Entraîneur E : peut modifier un Créneau récurrent de son Équipe (gerer_rdv)'
);
select isnt_empty(
  $$delete from recurring_slot where id = '60000000-0000-0000-0000-00000000000e' returning id$$,
  'Entraîneur E : peut supprimer un Créneau récurrent de son Équipe (gerer_rdv)'
);

-- ── 3. `training` INSERT, ex-training_insert_coach_cancel : l'Admin n'a pas renseigner_presence,
--       seule la branche auto_slot annulé + gerer_rdv l'autorise ──

set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000000e3';
select lives_ok(
  $$insert into training (team_id, starts_at, ends_at, source, cancelled) values ('10000000-0000-0000-0000-00000000000e', now() + interval '3 days', now() + interval '3 days 2 hours', 'auto_slot', true)$$,
  'Admin : peut matérialiser un Entraînement auto_slot annulé (gerer_rdv)'
);
select throws_like(
  $$insert into training (team_id, starts_at, ends_at, source, cancelled) values ('10000000-0000-0000-0000-00000000000e', now() + interval '4 days', now() + interval '4 days 2 hours', 'auto_slot', false)$$,
  '%row-level security%',
  'Admin : ne peut PAS matérialiser un Entraînement auto_slot non annulé (pas renseigner_presence)'
);

reset role;
select * from finish();
rollback;

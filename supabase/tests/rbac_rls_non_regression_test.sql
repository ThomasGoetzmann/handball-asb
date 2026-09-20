-- Non-régression RLS post-RBAC (issue #155, exigence stricte de Thomas #145) : les policies
-- réécrites en section 9 de 20260906150000_rbac_role_permission_schema.sql doivent produire
-- exactement les mêmes décisions d'accès que l'ancien modèle is_admin()/has_active_membership(role),
-- à deux exceptions explicitement décidées (résolution #145, testées ci-dessous) : l'Admin ne
-- détient plus gerer_selection_match ni renseigner_presence. La section 1 (lecture `team`) a depuis
-- été mise à jour pour refléter team_select_authenticated (issue #190, écran Calendrier).
--
-- Fixtures posées en tant que postgres (RLS non appliquée) ; les assertions elles-mêmes tournent
-- sous le rôle `authenticated`, avec `request.jwt.claim.sub` simulant chaque Utilisateur — même
-- mécanique que PostgREST en prod (voir auth.uid()).
begin;
select plan(15);

-- ── Fixtures ────────────────────────────────────────────────────────────

insert into auth.users (id) values
  ('00000000-0000-0000-0000-0000000000a1'), -- player_a (Joueur, Équipe A)
  ('00000000-0000-0000-0000-0000000000a2'), -- coach_a (Entraîneur, Équipe A)
  ('00000000-0000-0000-0000-0000000000a3'), -- admin_g (Admin, global)
  ('00000000-0000-0000-0000-0000000000b1'), -- player_b (Joueur, Équipe B — extérieur à A)
  ('00000000-0000-0000-0000-0000000000c1'); -- no_role (aucun Rôle nulle part)

insert into public."user" (id, display_name) values
  ('00000000-0000-0000-0000-0000000000a1', 'Player A'),
  ('00000000-0000-0000-0000-0000000000a2', 'Coach A'),
  ('00000000-0000-0000-0000-0000000000a3', 'Admin G'),
  ('00000000-0000-0000-0000-0000000000b1', 'Player B'),
  ('00000000-0000-0000-0000-0000000000c1', 'No Role');

insert into public.team (id, name) values
  ('10000000-0000-0000-0000-00000000000a', 'Equipe A'),
  ('10000000-0000-0000-0000-00000000000b', 'Equipe B');

insert into public.membership (user_id, team_id, role_id)
select '00000000-0000-0000-0000-0000000000a1', '10000000-0000-0000-0000-00000000000a', id from public.role where name = 'player';
insert into public.membership (user_id, team_id, role_id)
select '00000000-0000-0000-0000-0000000000a2', '10000000-0000-0000-0000-00000000000a', id from public.role where name = 'coach';
insert into public.membership (user_id, team_id, role_id)
select '00000000-0000-0000-0000-0000000000b1', '10000000-0000-0000-0000-00000000000b', id from public.role where name = 'player';

insert into public.user_role (user_id, role_id)
select '00000000-0000-0000-0000-0000000000a3', id from public.role where name = 'admin';

insert into public.competition (id, team_id, label)
values ('20000000-0000-0000-0000-00000000000a', '10000000-0000-0000-0000-00000000000a', 'Comp A');

insert into public.match (id, team_id, competition_id, starts_at, source)
values ('30000000-0000-0000-0000-00000000000a', '10000000-0000-0000-0000-00000000000a', '20000000-0000-0000-0000-00000000000a', now() + interval '7 days', 'manual');

insert into public.response (id, user_id, match_id, value)
values ('40000000-0000-0000-0000-00000000000a', '00000000-0000-0000-0000-0000000000a1', '30000000-0000-0000-0000-00000000000a', 'present');

insert into public.training (id, team_id, starts_at, ends_at, source)
values ('50000000-0000-0000-0000-00000000000a', '10000000-0000-0000-0000-00000000000a', now() + interval '30 days', now() + interval '30 days 2 hours', 'auto_slot');

insert into public.scraper_run (ran_at, success, match_count) values (now(), true, 3);

-- ── 1. Lecture `team` : voir_statistiques recouvre le bypass Admin, et
--       team_select_authenticated (issue #190, écran Calendrier) ouvre la
--       table à tout authenticated depuis, quel que soit le Rôle ─────────

set local role authenticated;
set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000000a1';
select is(
  (select count(*)::int from team where id in ('10000000-0000-0000-0000-00000000000a', '10000000-0000-0000-0000-00000000000b')),
  2,
  'Joueur A : voit désormais aussi les Équipes hors de la sienne (team_select_authenticated, issue #190)'
);

set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000000a3';
select is(
  (select count(*)::int from team where id in ('10000000-0000-0000-0000-00000000000a', '10000000-0000-0000-0000-00000000000b')),
  2,
  'Admin : voit les deux Équipes de fixture (voir_statistiques global, sans y être Adhérent)'
);

set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000000c1';
select is(
  (select count(*)::int from team where id in ('10000000-0000-0000-0000-00000000000a', '10000000-0000-0000-0000-00000000000b')),
  2,
  'Sans Rôle : voit désormais aussi les Équipes de fixture (team_select_authenticated, issue #190 — écran Calendrier ouvert à tout authenticated)'
);

-- ── 2. `membership_insert_coach` → gerer_adhesions, retirée du Coach (résolution #174) ────
-- gerer_adhesions n'est plus détenue que par des Rôles globaux (Admin/Responsable, via
-- user_role) : plus de scénario de scope Équipe à vérifier ici, has_permission() couvre déjà
-- le bypass global quel que soit p_team_id (voir has_permission_test.sql).

set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000000a2';
select throws_like(
  $$insert into membership (user_id, team_id, role_id) select '00000000-0000-0000-0000-0000000000b1', '10000000-0000-0000-0000-00000000000a', id from role where name = 'player'$$,
  '%row-level security%',
  'Entraîneur A : ne peut PLUS ajouter d''Adhésion, même sur sa propre Équipe (gerer_adhesions retirée du Coach, résolution #174)'
);

set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000000a3';
select lives_ok(
  $$insert into membership (user_id, team_id, role_id) select '00000000-0000-0000-0000-0000000000c1', '10000000-0000-0000-0000-00000000000b', id from role where name = 'coach'$$,
  'Admin : peut ajouter une Adhésion sur n''importe quelle Équipe (gerer_adhesions global)'
);

-- ── 3. `training_insert_member_or_coach` : auto_slot (Joueur) vs manual (Coach) ──

set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000000a1';
select lives_ok(
  $$insert into training (team_id, starts_at, ends_at, source) values ('10000000-0000-0000-0000-00000000000a', now() + interval '1 day', now() + interval '1 day 2 hours', 'auto_slot')$$,
  'Joueur A : peut matérialiser un Entraînement auto_slot (renseigner_presence)'
);

select throws_like(
  $$insert into training (team_id, starts_at, ends_at, source) values ('10000000-0000-0000-0000-00000000000a', now() + interval '2 days', now() + interval '2 days 2 hours', 'manual')$$,
  '%row-level security%',
  'Joueur A : ne peut PAS créer un Entraînement manuel (pas gerer_rdv)'
);

set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000000a2';
select lives_ok(
  $$insert into training (team_id, starts_at, ends_at, source) values ('10000000-0000-0000-0000-00000000000a', now() + interval '2 days', now() + interval '2 days 2 hours', 'manual')$$,
  'Entraîneur A : peut créer un Entraînement manuel (gerer_rdv)'
);

-- ── 4. `response_insert_self_or_coach` : self (renseigner_presence) vs tiers (saisir_reponse_tiers) ──

set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000000a1';
select lives_ok(
  $$insert into response (user_id, training_id, value) values ('00000000-0000-0000-0000-0000000000a1', '50000000-0000-0000-0000-00000000000a', 'present')$$,
  'Joueur A : peut déclarer sa propre Réponse sur son Équipe (renseigner_presence)'
);

select throws_like(
  $$insert into response (user_id, entered_by_user_id, training_id, value) values ('00000000-0000-0000-0000-0000000000c1', '00000000-0000-0000-0000-0000000000a1', '50000000-0000-0000-0000-00000000000a', 'present')$$,
  '%row-level security%',
  'Joueur A : ne peut PAS saisir la Réponse d''un tiers (pas saisir_reponse_tiers)'
);

set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000000a2';
select lives_ok(
  $$insert into response (user_id, entered_by_user_id, training_id, value) values ('00000000-0000-0000-0000-0000000000c1', '00000000-0000-0000-0000-0000000000a2', '50000000-0000-0000-0000-00000000000a', 'absent')$$,
  'Entraîneur A : peut saisir la Réponse d''un tiers sur sa propre Équipe (saisir_reponse_tiers)'
);

-- ── 5. `match_selection_insert_coach` → gerer_selection_match : l'Admin en est explicitement
--       exclu (résolution #145) — le cas de non-régression le plus important de cette suite.

set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000000a3';
select throws_like(
  $$insert into match_selection (response_id, selected_by) values ('40000000-0000-0000-0000-00000000000a', '00000000-0000-0000-0000-0000000000a3')$$,
  '%row-level security%',
  'Admin : ne peut PAS sélectionner un Joueur pour un Match (gerer_selection_match retiré de l''Admin, résolution #145)'
);

set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000000a2';
select lives_ok(
  $$insert into match_selection (response_id, selected_by) values ('40000000-0000-0000-0000-00000000000a', '00000000-0000-0000-0000-0000000000a2')$$,
  'Entraîneur A : peut sélectionner un Joueur Présent pour un Match de son Équipe (gerer_selection_match)'
);

-- ── 6. `scraper_run_select_admin` → declencher_scraper ─────────────────────

set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000000a3';
select is(
  (select count(*)::int from scraper_run),
  1,
  'Admin : voit l''historique du scraper (declencher_scraper)'
);

set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000000a2';
select is(
  (select count(*)::int from scraper_run),
  0,
  'Entraîneur A : ne voit PAS l''historique du scraper (pas declencher_scraper)'
);

reset role;
select * from finish();
rollback;

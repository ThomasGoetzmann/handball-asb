-- Écriture sur les Rôles globaux (issue #179, résolution #174) : policies RLS INSERT/DELETE sur
-- user_role gated par gerer_roles_globaux, et trigger garde-fou bloquant toute écriture cliente
-- visant le Rôle Admin, quelle que soit la Permission de l'appelant.
--
-- Fixtures posées en tant que postgres (RLS non appliquée) ; les assertions tournent sous le rôle
-- `authenticated`, avec `request.jwt.claim.sub` simulant chaque Utilisateur (même mécanique que
-- rbac_rls_non_regression_test.sql).
begin;
select plan(9);

-- ── Fixtures ────────────────────────────────────────────────────────────

insert into auth.users (id) values
  ('00000000-0000-0000-0000-0000000000d1'), -- coach_d (Entraîneur, aucun Rôle global)
  ('00000000-0000-0000-0000-0000000000d2'), -- manager_d (Responsable, Rôle global)
  ('00000000-0000-0000-0000-0000000000d3'), -- admin_d (Admin, Rôle global)
  ('00000000-0000-0000-0000-0000000000d4'); -- target_d (cible des attributions/retraits)

insert into public."user" (id, display_name) values
  ('00000000-0000-0000-0000-0000000000d1', 'Coach D'),
  ('00000000-0000-0000-0000-0000000000d2', 'Manager D'),
  ('00000000-0000-0000-0000-0000000000d3', 'Admin D'),
  ('00000000-0000-0000-0000-0000000000d4', 'Target D');

insert into public.team (id, name) values
  ('10000000-0000-0000-0000-00000000000d', 'Equipe D');

insert into public.membership (user_id, team_id, role_id)
select '00000000-0000-0000-0000-0000000000d1', '10000000-0000-0000-0000-00000000000d', id
from public.role where name = 'coach';

insert into public.user_role (user_id, role_id)
select '00000000-0000-0000-0000-0000000000d2', id from public.role where name = 'manager';

insert into public.user_role (user_id, role_id)
select '00000000-0000-0000-0000-0000000000d3', id from public.role where name = 'admin';

-- ── 1. `user` : gerer_utilisateurs permet désormais au Responsable de Bloquer un tiers ────

set local role authenticated;
set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000000d2';
select lives_ok(
  $$update "user" set blocked = true where id = '00000000-0000-0000-0000-0000000000d4'$$,
  'Responsable : peut Bloquer un tiers (gerer_utilisateurs, résolution #174)'
);

update public."user" set blocked = false where id = '00000000-0000-0000-0000-0000000000d4';

-- UPDATE agit comme un filtre RLS (using), pas comme une contrainte : une ligne hors du filtre
-- n'est pas écrite mais ne lève pas non plus d'exception — d'où un test sur le nombre de lignes
-- touchées plutôt que throws_like (réservé aux violations de with check sur INSERT).
set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000000d1';
with attempt as (
  update "user" set blocked = true where id = '00000000-0000-0000-0000-0000000000d4' returning 1
)
select is(
  (select count(*)::int from attempt),
  0,
  'Entraîneur : ne peut PAS Bloquer un tiers (pas gerer_utilisateurs, aucune ligne modifiée)'
);

-- ── 2. `user_role` INSERT : gerer_roles_globaux, Rôle Admin exclu ──────────

select throws_like(
  $$insert into user_role (user_id, role_id) select '00000000-0000-0000-0000-0000000000d4', id from role where name = 'volunteer'$$,
  '%row-level security%',
  'Entraîneur : ne peut PAS attribuer le Rôle Bénévole (pas gerer_roles_globaux)'
);

set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000000d2';
select lives_ok(
  $$insert into user_role (user_id, role_id) select '00000000-0000-0000-0000-0000000000d4', id from role where name = 'volunteer'$$,
  'Responsable : peut attribuer le Rôle Bénévole à un tiers (gerer_roles_globaux)'
);

select lives_ok(
  $$insert into user_role (user_id, role_id) select '00000000-0000-0000-0000-0000000000d4', id from role where name = 'manager'$$,
  'Responsable : peut attribuer le Rôle Responsable à un tiers (gerer_roles_globaux)'
);

select throws_like(
  $$insert into user_role (user_id, role_id) select '00000000-0000-0000-0000-0000000000d4', id from role where name = 'admin'$$,
  '%row-level security%',
  'Responsable : ne peut PAS attribuer le Rôle Admin (policy RLS, jamais assignable via l''app)'
);

-- ── 3. `user_role` DELETE : symétrique, Rôle Admin exclu même pour un Admin ────

select lives_ok(
  $$delete from user_role where user_id = '00000000-0000-0000-0000-0000000000d4' and role_id in (select id from role where name = 'volunteer')$$,
  'Responsable : peut retirer le Rôle Bénévole d''un tiers (gerer_roles_globaux)'
);

-- DELETE agit lui aussi comme un filtre RLS (using) : même raisonnement que l'UPDATE ci-dessus.
set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000000d3';
with attempt as (
  delete from user_role where user_id = '00000000-0000-0000-0000-0000000000d3' and role_id in (select id from role where name = 'admin') returning 1
)
select is(
  (select count(*)::int from attempt),
  0,
  'Admin : ne peut PAS retirer son propre Rôle Admin (personne ne peut, via l''app, aucune ligne supprimée)'
);

-- ── 4. Trigger garde-fou : bloque même si la policy RLS est contournée ────
-- Le trigger est la dernière ligne de défense (résolution #174) : `auth.role()` lit
-- `request.jwt.claim.role`, indépendamment du rôle Postgres réel — on simule ici un appel
-- originaire de l'app (role='authenticated') tout en restant `postgres` (propriétaire de table,
-- RLS non appliquée), pour vérifier que le trigger seul, sans le filet de la policy, bloque déjà
-- l'écriture visant le Rôle Admin.

reset role;
set local request.jwt.claim.role = 'authenticated';
select throws_like(
  $$insert into user_role (user_id, role_id) select '00000000-0000-0000-0000-0000000000d4', id from role where name = 'admin'$$,
  '%Admin%',
  'Trigger garde-fou : bloque l''attribution du Rôle Admin même si la policy RLS est contournée'
);

select * from finish();
rollback;

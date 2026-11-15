-- Tests unitaires de public.has_permission() (issue #155, ADR-0001) — appelée directement, avec la
-- session (request.jwt.claim.sub) de l'Utilisateur interrogé : elle ne répond que pour lui (voir
-- rbac_rls_non_regression_test.sql pour les policies elles-mêmes).
begin;
select plan(13);

insert into auth.users (id) values
  ('00000000-0000-0000-0000-000000000001'),
  ('00000000-0000-0000-0000-000000000002'),
  ('00000000-0000-0000-0000-000000000003'),
  ('00000000-0000-0000-0000-000000000004'),
  ('00000000-0000-0000-0000-000000000005');

insert into public."user" (id, display_name) values
  ('00000000-0000-0000-0000-000000000001', 'Joueur Test'),
  ('00000000-0000-0000-0000-000000000002', 'Coach Test'),
  ('00000000-0000-0000-0000-000000000003', 'Admin Test'),
  ('00000000-0000-0000-0000-000000000004', 'Sans Role Test'),
  ('00000000-0000-0000-0000-000000000005', 'Benevole Test');

insert into public.team (id, name) values
  ('10000000-0000-0000-0000-000000000001', 'Equipe A'),
  ('10000000-0000-0000-0000-000000000002', 'Equipe B');

insert into public.membership (user_id, team_id, role_id)
select '00000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000001', id
from public.role where name = 'player';

insert into public.membership (user_id, team_id, role_id)
select '00000000-0000-0000-0000-000000000002', '10000000-0000-0000-0000-000000000001', id
from public.role where name = 'coach';

insert into public.user_role (user_id, role_id)
select '00000000-0000-0000-0000-000000000003', id from public.role where name = 'admin';

insert into public.user_role (user_id, role_id)
select '00000000-0000-0000-0000-000000000005', id from public.role where name = 'volunteer';

set local request.jwt.claim.sub = '00000000-0000-0000-0000-000000000001';

select ok(
  public.has_permission('00000000-0000-0000-0000-000000000001', 'renseigner_presence', '10000000-0000-0000-0000-000000000001'),
  'Joueur a renseigner_presence sur son Équipe'
);

set local request.jwt.claim.sub = '00000000-0000-0000-0000-000000000001';

select ok(
  not public.has_permission('00000000-0000-0000-0000-000000000001', 'gerer_rdv', '10000000-0000-0000-0000-000000000001'),
  'Joueur n''a pas gerer_rdv'
);

set local request.jwt.claim.sub = '00000000-0000-0000-0000-000000000002';

select ok(
  public.has_permission('00000000-0000-0000-0000-000000000002', 'gerer_rdv', '10000000-0000-0000-0000-000000000001'),
  'Entraîneur a gerer_rdv sur son Équipe'
);

set local request.jwt.claim.sub = '00000000-0000-0000-0000-000000000002';

select ok(
  not public.has_permission('00000000-0000-0000-0000-000000000002', 'gerer_rdv', '10000000-0000-0000-0000-000000000002'),
  'Entraîneur n''a pas gerer_rdv sur une autre Équipe (scope Équipe strict, pas de fuite inter-Équipe)'
);

set local request.jwt.claim.sub = '00000000-0000-0000-0000-000000000003';

select ok(
  public.has_permission('00000000-0000-0000-0000-000000000003', 'gerer_rdv', '10000000-0000-0000-0000-000000000002'),
  'Admin a gerer_rdv sur n''importe quelle Équipe (Rôle global, aucune Adhésion nécessaire)'
);

set local request.jwt.claim.sub = '00000000-0000-0000-0000-000000000003';

select ok(
  not public.has_permission('00000000-0000-0000-0000-000000000003', 'gerer_selection_match', '10000000-0000-0000-0000-000000000001'),
  'Admin n''a pas gerer_selection_match (résolution #145, exception explicite)'
);

set local request.jwt.claim.sub = '00000000-0000-0000-0000-000000000003';

select ok(
  not public.has_permission('00000000-0000-0000-0000-000000000003', 'renseigner_presence', '10000000-0000-0000-0000-000000000001'),
  'Admin n''a pas renseigner_presence (résolution #145, exception explicite)'
);

set local request.jwt.claim.sub = '00000000-0000-0000-0000-000000000004';

select ok(
  not public.has_permission('00000000-0000-0000-0000-000000000004', 'gerer_rdv', '10000000-0000-0000-0000-000000000001'),
  'Utilisateur sans aucun Rôle n''a aucune permission'
);

set local request.jwt.claim.sub = '00000000-0000-0000-0000-000000000005';

select ok(
  not public.has_permission('00000000-0000-0000-0000-000000000005', 'gerer_rdv', '10000000-0000-0000-0000-000000000001'),
  'Bénévole n''a aucune permission pour l''instant (résolution #145 : grille vide en v1)'
);

set local request.jwt.claim.sub = '00000000-0000-0000-0000-000000000002';

select ok(
  public.has_permission('00000000-0000-0000-0000-000000000002', 'gerer_rdv'),
  'p_team_id NULL : existentiel sur toutes les Équipes de l''Entraîneur (ex. create-user)'
);

set local request.jwt.claim.sub = '00000000-0000-0000-0000-000000000004';

select ok(
  not public.has_permission('00000000-0000-0000-0000-000000000004', 'gerer_rdv'),
  'p_team_id NULL : reste faux pour un Utilisateur sans Rôle'
);

set local request.jwt.claim.sub = '00000000-0000-0000-0000-000000000001';

select ok(
  not public.has_permission('00000000-0000-0000-0000-000000000002', 'gerer_rdv', '10000000-0000-0000-0000-000000000001'),
  'Un Utilisateur connecté ne peut pas connaître les permissions d''un autre (Joueur interroge l''Entraîneur)'
);

reset request.jwt.claim.sub;

select is(
  public.has_permission('00000000-0000-0000-0000-000000000003', 'gerer_rdv', '10000000-0000-0000-0000-000000000002'),
  false,
  'Sans session : false, pas null, même pour un Admin'
);

select * from finish();
rollback;

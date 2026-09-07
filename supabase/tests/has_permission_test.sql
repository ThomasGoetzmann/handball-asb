-- Tests unitaires de public.has_permission() (issue #155, ADR-0001) — appelée directement avec un
-- user_id explicite, sans simulation de session (pas besoin de auth.uid()/RLS ici, voir
-- rbac_rls_non_regression_test.sql pour les policies elles-mêmes).
begin;
select plan(11);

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

select ok(
  public.has_permission('00000000-0000-0000-0000-000000000001', 'renseigner_presence', '10000000-0000-0000-0000-000000000001'),
  'Joueur a renseigner_presence sur son Équipe'
);

select ok(
  not public.has_permission('00000000-0000-0000-0000-000000000001', 'gerer_rdv', '10000000-0000-0000-0000-000000000001'),
  'Joueur n''a pas gerer_rdv'
);

select ok(
  public.has_permission('00000000-0000-0000-0000-000000000002', 'gerer_rdv', '10000000-0000-0000-0000-000000000001'),
  'Entraîneur a gerer_rdv sur son Équipe'
);

select ok(
  not public.has_permission('00000000-0000-0000-0000-000000000002', 'gerer_rdv', '10000000-0000-0000-0000-000000000002'),
  'Entraîneur n''a pas gerer_rdv sur une autre Équipe (scope Équipe strict, pas de fuite inter-Équipe)'
);

select ok(
  public.has_permission('00000000-0000-0000-0000-000000000003', 'gerer_rdv', '10000000-0000-0000-0000-000000000002'),
  'Admin a gerer_rdv sur n''importe quelle Équipe (Rôle global, aucune Adhésion nécessaire)'
);

select ok(
  not public.has_permission('00000000-0000-0000-0000-000000000003', 'gerer_selection_match', '10000000-0000-0000-0000-000000000001'),
  'Admin n''a pas gerer_selection_match (résolution #145, exception explicite)'
);

select ok(
  not public.has_permission('00000000-0000-0000-0000-000000000003', 'renseigner_presence', '10000000-0000-0000-0000-000000000001'),
  'Admin n''a pas renseigner_presence (résolution #145, exception explicite)'
);

select ok(
  not public.has_permission('00000000-0000-0000-0000-000000000004', 'gerer_rdv', '10000000-0000-0000-0000-000000000001'),
  'Utilisateur sans aucun Rôle n''a aucune permission'
);

select ok(
  not public.has_permission('00000000-0000-0000-0000-000000000005', 'gerer_rdv', '10000000-0000-0000-0000-000000000001'),
  'Bénévole n''a aucune permission pour l''instant (résolution #145 : grille vide en v1)'
);

select ok(
  public.has_permission('00000000-0000-0000-0000-000000000002', 'gerer_rdv'),
  'p_team_id NULL : existentiel sur toutes les Équipes de l''Entraîneur (ex. create-user)'
);

select ok(
  not public.has_permission('00000000-0000-0000-0000-000000000004', 'gerer_rdv'),
  'p_team_id NULL : reste faux pour un Utilisateur sans Rôle'
);

select * from finish();
rollback;

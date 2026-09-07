-- Le Responsable (Rôle global au Club, comme l'Admin) voit désormais toutes les Équipes en
-- lecture, via voir_statistiques (issue #159 : le sélecteur d'Équipe de l'écran Entraînement doit
-- lister systématiquement toutes les Équipes pour Admin ET Responsable, qui n'ont en général
-- aucune Adhésion). Complète rbac_seed_test.sql (grille role_permission) avec la vérification RLS
-- correspondante (team_select_member) — voir aussi rbac_rls_non_regression_test.sql pour le même
-- test côté Admin.
begin;
select plan(2);

insert into auth.users (id) values
  ('00000000-0000-0000-0000-0000000000d1'); -- manager_g (Responsable, global)

insert into public."user" (id, display_name) values
  ('00000000-0000-0000-0000-0000000000d1', 'Responsable G');

insert into public.team (id, name) values
  ('10000000-0000-0000-0000-00000000000c', 'Equipe C'),
  ('10000000-0000-0000-0000-00000000000d', 'Equipe D');

insert into public.user_role (user_id, role_id)
select '00000000-0000-0000-0000-0000000000d1', id from public.role where name = 'manager';

set local role authenticated;
set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000000d1';

select is(
  (select count(*)::int from team where id in ('10000000-0000-0000-0000-00000000000c', '10000000-0000-0000-0000-00000000000d')),
  2,
  'Responsable : voit les deux Équipes de fixture (voir_statistiques global, sans y être Adhérent)'
);

select ok(
  public.has_permission('00000000-0000-0000-0000-0000000000d1', 'voir_statistiques', '10000000-0000-0000-0000-00000000000c'),
  'Responsable : voir_statistiques accordé quelle que soit l''Équipe (Rôle global)'
);

reset role;
select * from finish();
rollback;

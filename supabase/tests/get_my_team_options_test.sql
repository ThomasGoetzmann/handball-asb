-- Options d'Équipe de l'Utilisateur courant en un seul appel (remplace 3 RPC has_permission par
-- Équipe côté client) : mêmes règles de visibilité que TrainingService.LoadTeamOptionsAsync —
-- Équipe visible si Joueur, Entraîneur/Admin ou voir_statistiques.
begin;
select plan(5);

insert into auth.users (id) values
  ('00000000-0000-0000-0000-0000000000e1'), -- joueur A + coach B
  ('00000000-0000-0000-0000-0000000000e2'), -- bénévole sans Adhésion
  ('00000000-0000-0000-0000-0000000000e3'); -- responsable (global)

insert into public."user" (id, display_name) values
  ('00000000-0000-0000-0000-0000000000e1', 'Joueur Coach'),
  ('00000000-0000-0000-0000-0000000000e2', 'Benevole E'),
  ('00000000-0000-0000-0000-0000000000e3', 'Responsable E');

insert into public.team (id, name) values
  ('10000000-0000-0000-0000-0000000000e1', 'Equipe EA'),
  ('10000000-0000-0000-0000-0000000000e2', 'Equipe EB'),
  ('10000000-0000-0000-0000-0000000000e3', 'Equipe EC');

insert into public.membership (user_id, team_id, role_id)
select '00000000-0000-0000-0000-0000000000e1', '10000000-0000-0000-0000-0000000000e1', id from public.role where name = 'player';
insert into public.membership (user_id, team_id, role_id)
select '00000000-0000-0000-0000-0000000000e1', '10000000-0000-0000-0000-0000000000e2', id from public.role where name = 'coach';

insert into public.user_role (user_id, role_id)
select '00000000-0000-0000-0000-0000000000e2', id from public.role where name = 'volunteer';
insert into public.user_role (user_id, role_id)
select '00000000-0000-0000-0000-0000000000e3', id from public.role where name = 'manager';

set local role authenticated;
set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000000e1';

select results_eq(
  $$ select team_name, is_player, is_coach_or_admin, can_see_stats
     from public.get_my_team_options()
     where team_id in ('10000000-0000-0000-0000-0000000000e1', '10000000-0000-0000-0000-0000000000e2', '10000000-0000-0000-0000-0000000000e3')
     order by team_name $$,
  $$ values ('Equipe EA'::text, true, false, false), ('Equipe EB'::text, false, true, true) $$,
  'Joueur A + Entraîneur B : EA (joueur seul) et EB (coach), pas EC (aucun lien)'
);

set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000000e2';

select is(
  (select count(*)::int from public.get_my_team_options()
   where team_id in ('10000000-0000-0000-0000-0000000000e1', '10000000-0000-0000-0000-0000000000e2', '10000000-0000-0000-0000-0000000000e3')),
  0,
  'Bénévole sans Adhésion : aucune Équipe visible'
);

set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000000e3';

select results_eq(
  $$ select team_name, is_player, can_see_stats
     from public.get_my_team_options()
     where team_id in ('10000000-0000-0000-0000-0000000000e1', '10000000-0000-0000-0000-0000000000e2', '10000000-0000-0000-0000-0000000000e3')
     order by team_name $$,
  $$ values ('Equipe EA'::text, false, true), ('Equipe EB'::text, false, true), ('Equipe EC'::text, false, true) $$,
  'Responsable : voit toutes les Équipes via voir_statistiques, sans y être Joueur'
);

select is(
  (select array_agg(team_name order by team_name) from public.get_my_team_options()
   where team_id in ('10000000-0000-0000-0000-0000000000e1', '10000000-0000-0000-0000-0000000000e2', '10000000-0000-0000-0000-0000000000e3')),
  array['Equipe EA', 'Equipe EB', 'Equipe EC'],
  'Triées par nom'
);

select is(
  (select is_coach_or_admin from public.get_my_team_options() where team_id = '10000000-0000-0000-0000-0000000000e1'),
  false,
  'Responsable : n''a pas gerer_rdv (réservé Entraîneur/Admin)'
);

reset role;
select * from finish();
rollback;

-- Match FFHB modifié (issue #207) : `source = 'ffhb_modified_manually'` est accepté,
-- mais seul un Match créé à la main (`manual`) reste supprimable par l'Entraîneur.
begin;
select plan(3);

insert into auth.users (id) values ('00000000-0000-0000-0000-0000000007a2');
insert into public."user" (id, display_name) values ('00000000-0000-0000-0000-0000000007a2', 'Coach');
insert into public.team (id, name) values ('10000000-0000-0000-0000-0000000007aa', 'Equipe');
insert into public.membership (user_id, team_id, role_id)
select '00000000-0000-0000-0000-0000000007a2', '10000000-0000-0000-0000-0000000007aa', id from public.role where name = 'coach';
insert into public.competition (id, team_id, label)
values ('20000000-0000-0000-0000-0000000007aa', '10000000-0000-0000-0000-0000000007aa', 'SM1');

insert into public.match (id, team_id, competition_id, ext_match_id, source) values
  ('30000000-0000-0000-0000-0000000007a1', '10000000-0000-0000-0000-0000000007aa', '20000000-0000-0000-0000-0000000007aa', null, 'manual'),
  ('30000000-0000-0000-0000-0000000007a2', '10000000-0000-0000-0000-0000000007aa', '20000000-0000-0000-0000-0000000007aa', 'X1', 'ffhb_modified_manually');

select throws_ok(
  $$insert into public.match (team_id, competition_id, source)
    values ('10000000-0000-0000-0000-0000000007aa', '20000000-0000-0000-0000-0000000007aa', 'autre')$$,
  '23514',
  null,
  'Une source inconnue est refusée par la contrainte CHECK'
);

set local role authenticated;
set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000007a2';

delete from public.match where id in ('30000000-0000-0000-0000-0000000007a1', '30000000-0000-0000-0000-0000000007a2');

reset role;

select is(
  (select count(*)::int from public.match where id = '30000000-0000-0000-0000-0000000007a1'),
  0,
  'Entraîneur : peut supprimer un Match créé à la main'
);

select is(
  (select count(*)::int from public.match where id = '30000000-0000-0000-0000-0000000007a2'),
  1,
  'Entraîneur : ne peut PAS supprimer un Match FFHB modifié (la synchro le recréerait)'
);

select * from finish();
rollback;

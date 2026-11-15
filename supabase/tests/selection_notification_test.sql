-- Notification de Sélection (issue #203) : la table selection_notification lie un Utilisateur à un
-- Match, elle est purgée à l'Anonymisation de la Saison et n'est accessible qu'à la Function
-- (service_role), jamais directement à un Utilisateur connecté.
begin;
select plan(7);

insert into auth.users (id) values
  ('00000000-0000-0000-0000-0000000000f1'), -- joueur
  ('00000000-0000-0000-0000-0000000000f2'); -- Entraîneur

insert into public."user" (id, display_name) values
  ('00000000-0000-0000-0000-0000000000f1', 'Joueur F'),
  ('00000000-0000-0000-0000-0000000000f2', 'Coach F');

insert into public.team (id, name) values ('10000000-0000-0000-0000-0000000000f1', 'Equipe F');

insert into public.membership (user_id, team_id, role_id)
select '00000000-0000-0000-0000-0000000000f2', '10000000-0000-0000-0000-0000000000f1', id from public.role where name = 'coach';

insert into public.competition (id, team_id, label) values
  ('20000000-0000-0000-0000-0000000000f1', '10000000-0000-0000-0000-0000000000f1', 'SM1');

-- Un Match de la Saison 2024-2025 (à anonymiser) et un de la Saison 2025-2026 (à conserver).
insert into public.match (id, team_id, competition_id, starts_at, source) values
  ('30000000-0000-0000-0000-0000000000f1', '10000000-0000-0000-0000-0000000000f1', '20000000-0000-0000-0000-0000000000f1', '2024-10-05 18:00:00+00', 'manual'),
  ('30000000-0000-0000-0000-0000000000f2', '10000000-0000-0000-0000-0000000000f1', '20000000-0000-0000-0000-0000000000f1', '2025-10-04 18:00:00+00', 'manual');

insert into public.selection_notification (match_id, user_id) values
  ('30000000-0000-0000-0000-0000000000f1', '00000000-0000-0000-0000-0000000000f1'),
  ('30000000-0000-0000-0000-0000000000f2', '00000000-0000-0000-0000-0000000000f1');

select public.anonymize_season_responses('2024-07-01', '00000000-0000-0000-0000-0000000000f2');

select is(
  (select count(*)::int from public.selection_notification where match_id = '30000000-0000-0000-0000-0000000000f1'),
  0,
  'L''Anonymisation d''une Saison supprime les lignes selection_notification de ses Matchs'
);

select is(
  (select count(*)::int from public.selection_notification where match_id = '30000000-0000-0000-0000-0000000000f2'),
  1,
  'L''Anonymisation d''une Saison conserve les lignes selection_notification des autres Saisons'
);

select ok(
  has_table_privilege('service_role', 'public.selection_notification', 'select, insert, delete'),
  'service_role garde l''accès à selection_notification (Edge Function notify-selection)'
);

set local role authenticated;
set local request.jwt.claim.sub = '00000000-0000-0000-0000-0000000000f2';

select throws_ok(
  'select count(*) from public.selection_notification',
  '42501',
  null,
  'Un Entraîneur connecté ne peut pas lire selection_notification (réservé à la Function)'
);

select throws_ok(
  $$insert into public.selection_notification (match_id, user_id)
    values ('30000000-0000-0000-0000-0000000000f2', '00000000-0000-0000-0000-0000000000f2')$$,
  '42501',
  null,
  'Un Entraîneur connecté ne peut pas écrire dans selection_notification'
);

reset role;
set local role anon;

select throws_ok(
  'select count(*) from public.selection_notification',
  '42501',
  null,
  'anon ne peut pas lire selection_notification'
);

select throws_ok(
  $$insert into public.selection_notification (match_id, user_id)
    values ('30000000-0000-0000-0000-0000000000f2', '00000000-0000-0000-0000-0000000000f2')$$,
  '42501',
  null,
  'anon ne peut pas écrire dans selection_notification'
);

select * from finish();
rollback;

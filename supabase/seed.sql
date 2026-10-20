-- Environnement de test local pour vérification manuelle "Double sélection" (issue #170).
-- Chargé uniquement par `supabase db reset` (voir supabase/config.toml [db.seed]) : jamais
-- appliqué au projet distant, comptes/emails fictifs, sûr à committer.
--
-- Comptes créés (mot de passe jamais utilisé — flux passwordless, voir login) :
--   - admin.local@yopmail.com               (Admin, Rôle global — utilisé par les tests Playwright)
--   - entraineur.local@yopmail.com          (Entraîneur, Équipe SM)
--   - joueur01.local .. joueur25.local@yopmail.com (Joueur, Équipe SM)
--
-- Scénario, calibré pour un effectif de taille réaliste (25 Joueurs, 20 Présents par Match,
-- comme un vrai weekend de Compétition) : deux Matchs SM du même weekend (samedi/dimanche
-- calculés dynamiquement, toujours futurs), Compétition différente chacun (SM1/SM2).
--   - 15 Joueurs Présents aux DEUX Matchs (le noyau commun aux deux Compétitions) :
--       - 9 déjà Sélectionnés sur SM1 (samedi) — doivent afficher l'icône Double sélection
--         quand l'Entraîneur ouvre la Sélection de SM2 (dimanche).
--       - 6 Présents mais pas encore Sélectionnés nulle part — ne doivent jamais afficher l'icône
--         tant qu'ils ne sont pas Sélectionnés sur l'un des deux Matchs.
--   - 5 Joueurs Présents uniquement sur SM1, tous Sélectionnés (complètent le noyau à 14
--     Sélectionnés sur SM1, taille d'équipe réaliste) — jamais concernés par la Double sélection
--     (jamais Présents sur SM2).
--   - 5 Joueurs Présents uniquement sur SM2, aucun Sélectionné — la Sélection de SM2 reste "en
--     cours" (aucun Joueur Sélectionné sur SM2 lui-même), pour pouvoir tester la Sélection et
--     l'apparition/disparition de l'icône en direct.
-- Les deux Matchs SM sont des Matchs FFHB (source ffhb_scraping), comme en prod. Un Match amical
-- créé à la main le mercredi suivant (9 Joueurs shared_selected Sélectionnés) alimente la colonne
-- « Autre » de l'écran Statistiques.

create temporary table seed_double_selection_players (
  id uuid not null default gen_random_uuid(),
  display_name text not null,
  email text not null,
  group_name text not null -- 'shared_selected' | 'shared_unselected' | 'unique_sm1' | 'unique_sm2'
);

insert into seed_double_selection_players (display_name, email, group_name) values
  -- Présents aux deux Matchs, déjà Sélectionnés sur SM1 (samedi) — Double sélection visible sur SM2.
  ('Lucas Bauer',        'joueur01.local@yopmail.com', 'shared_selected'),
  ('Maxime Fischer',     'joueur02.local@yopmail.com', 'shared_selected'),
  ('Thomas Klein',       'joueur03.local@yopmail.com', 'shared_selected'),
  ('Nicolas Weber',      'joueur04.local@yopmail.com', 'shared_selected'),
  ('Julien Meyer',       'joueur05.local@yopmail.com', 'shared_selected'),
  ('Antoine Schmitt',    'joueur06.local@yopmail.com', 'shared_selected'),
  ('Romain Muller',      'joueur07.local@yopmail.com', 'shared_selected'),
  ('Pierre Wagner',      'joueur08.local@yopmail.com', 'shared_selected'),
  ('Alexandre Hoffmann', 'joueur09.local@yopmail.com', 'shared_selected'),
  -- Présents aux deux Matchs, pas encore Sélectionnés (nulle part) — jamais d'icône pour eux.
  ('Kevin Zimmermann',   'joueur10.local@yopmail.com', 'shared_unselected'),
  ('Florian Keller',     'joueur11.local@yopmail.com', 'shared_unselected'),
  ('Mathieu Schneider',  'joueur12.local@yopmail.com', 'shared_unselected'),
  ('Baptiste Roth',      'joueur13.local@yopmail.com', 'shared_unselected'),
  ('Quentin Wolff',      'joueur14.local@yopmail.com', 'shared_unselected'),
  ('Damien Braun',       'joueur15.local@yopmail.com', 'shared_unselected'),
  -- Présents sur SM1 uniquement, Sélectionnés (complètent l'équipe du samedi).
  ('Cédric Herrmann',    'joueur16.local@yopmail.com', 'unique_sm1'),
  ('Guillaume Fuchs',    'joueur17.local@yopmail.com', 'unique_sm1'),
  ('Vincent Vogel',      'joueur18.local@yopmail.com', 'unique_sm1'),
  ('Benoit Krieger',     'joueur19.local@yopmail.com', 'unique_sm1'),
  ('Simon Walter',       'joueur20.local@yopmail.com', 'unique_sm1'),
  -- Présents sur SM2 uniquement, aucun Sélectionné (Sélection du dimanche encore à faire).
  ('Adrien Lang',        'joueur21.local@yopmail.com', 'unique_sm2'),
  ('Yohann Frey',        'joueur22.local@yopmail.com', 'unique_sm2'),
  ('Sébastien Kraus',    'joueur23.local@yopmail.com', 'unique_sm2'),
  ('Loïc Steiner',       'joueur24.local@yopmail.com', 'unique_sm2'),
  ('Jérôme Wendling',    'joueur25.local@yopmail.com', 'unique_sm2');

do $$
declare
  v_entraineur_id uuid := gen_random_uuid();
  v_admin_id uuid := gen_random_uuid();
  v_team_id uuid;
  v_sm1_id uuid;
  v_sm2_id uuid;
  v_coach_role_id uuid;
  v_player_role_id uuid;
  v_next_saturday date;
  v_match_sm1_id uuid;
  v_match_sm2_id uuid;
  v_match_friendly_id uuid;
begin
  -- Weekend cible : le samedi de la semaine qui commence ~30 jours après aujourd'hui — toujours
  -- dans le futur, indépendamment du moment où ce seed est chargé.
  select (current_date + 30) + ((6 - extract(dow from (current_date + 30))::int + 7) % 7)
    into v_next_saturday;

  select id into v_team_id from public.team where name = 'SM';
  select id into v_sm1_id from public.competition where team_id = v_team_id and label = 'SM1';
  select id into v_sm2_id from public.competition where team_id = v_team_id and label = 'SM2';
  select id into v_coach_role_id from public.role where name = 'coach';
  select id into v_player_role_id from public.role where name = 'player';

  -- Tous les champs *_token à '' (jamais NULL) : GoTrue les scanne en string Go non-nullable
  -- (admin.generateLink échoue sinon avec "converting NULL to string").
  insert into auth.users (
    instance_id, id, aud, role, email, encrypted_password, email_confirmed_at,
    raw_app_meta_data, raw_user_meta_data, created_at, updated_at,
    confirmation_token, recovery_token, email_change_token_new, email_change, reauthentication_token
  )
  select '00000000-0000-0000-0000-000000000000'::uuid, v_entraineur_id, 'authenticated', 'authenticated',
         'entraineur.local@yopmail.com', '', now(), '{"provider":"email","providers":["email"]}'::jsonb, '{}'::jsonb, now(), now(), '', '', '', '', ''
  union all
  select '00000000-0000-0000-0000-000000000000'::uuid, v_admin_id, 'authenticated', 'authenticated',
         'admin.local@yopmail.com', '', now(), '{"provider":"email","providers":["email"]}'::jsonb, '{}'::jsonb, now(), now(), '', '', '', '', ''
  union all
  select '00000000-0000-0000-0000-000000000000'::uuid, id, 'authenticated', 'authenticated',
         email, '', now(), '{"provider":"email","providers":["email"]}'::jsonb, '{}'::jsonb, now(), now(), '', '', '', '', ''
  from seed_double_selection_players;

  insert into auth.identities (user_id, provider_id, identity_data, provider, last_sign_in_at, created_at, updated_at)
  select v_entraineur_id, v_entraineur_id::text,
         jsonb_build_object('sub', v_entraineur_id::text, 'email', 'entraineur.local@yopmail.com'), 'email', now(), now(), now()
  union all
  select v_admin_id, v_admin_id::text,
         jsonb_build_object('sub', v_admin_id::text, 'email', 'admin.local@yopmail.com'), 'email', now(), now(), now()
  union all
  select id, id::text, jsonb_build_object('sub', id::text, 'email', email), 'email', now(), now(), now()
  from seed_double_selection_players;

  -- public.user + Adhésions Équipe SM.
  insert into public."user" (id, display_name)
  select v_entraineur_id, 'Entraîneur Local'
  union all
  select v_admin_id, 'Admin Local'
  union all
  select id, display_name from seed_double_selection_players;

  -- Admin : Rôle global (user_role), sans Adhésion d'Équipe.
  insert into public.user_role (user_id, role_id)
  select v_admin_id, id from public.role where name = 'admin';

  insert into public.membership (user_id, team_id, role_id)
  values (v_entraineur_id, v_team_id, v_coach_role_id);

  insert into public.membership (user_id, team_id, role_id)
  select id, v_team_id, v_player_role_id from seed_double_selection_players;

  -- Deux Matchs SM, Compétitions différentes, même weekend (samedi/dimanche).
  insert into public.match (team_id, competition_id, starts_at, opponent, is_home, location, ext_match_id, source)
  values (v_team_id, v_sm1_id, (v_next_saturday + time '20:30') at time zone 'Europe/Paris', 'Adversaire Test SM1', true,
          'Complexe sportif, Rue des Sports, 67660 Betschdorf', 'seed-double-selection-sm1', 'ffhb_scraping')
  returning id into v_match_sm1_id;

  insert into public.match (team_id, competition_id, starts_at, opponent, is_home, location, ext_match_id, source)
  values (v_team_id, v_sm2_id, (v_next_saturday + 1 + time '15:00') at time zone 'Europe/Paris', 'Adversaire Test SM2', false,
          'Salle des sports, 3 Rue du Stade, 67590 Schweighouse-sur-Moder', 'seed-double-selection-sm2', 'ffhb_scraping')
  returning id into v_match_sm2_id;

  -- Match amical créé à la main (mercredi suivant), hors Sélections SM1 sur l'écran Statistiques.
  insert into public.match (team_id, competition_id, starts_at, opponent, is_home, location, source)
  values (v_team_id, v_sm1_id, (v_next_saturday + 4 + time '20:00') at time zone 'Europe/Paris', 'Amical Test', true,
          'Complexe sportif, Rue des Sports, 67660 Betschdorf', 'manual')
  returning id into v_match_friendly_id;

  -- Présences : le noyau commun (shared_*) répond Présent aux deux Matchs, chaque groupe
  -- "unique_*" répond Présent à un seul des deux.
  insert into public.response (user_id, match_id, value)
  select id, v_match_sm1_id, 'present' from seed_double_selection_players where group_name in ('shared_selected', 'shared_unselected', 'unique_sm1');

  insert into public.response (user_id, match_id, value)
  select id, v_match_sm2_id, 'present' from seed_double_selection_players where group_name in ('shared_selected', 'shared_unselected', 'unique_sm2');

  -- Sélection de SM1 (samedi) déjà faite par l'Entraîneur : shared_selected + unique_sm1 (14
  -- Sélectionnés). SM2 (dimanche) reste volontairement sans aucune Sélection.
  insert into public.match_selection (response_id, selected_by)
  select r.id, v_entraineur_id
  from public.response r
  join seed_double_selection_players p on p.id = r.user_id
  where r.match_id = v_match_sm1_id and p.group_name in ('shared_selected', 'unique_sm1');

  insert into public.response (user_id, match_id, value)
  select id, v_match_friendly_id, 'present' from seed_double_selection_players where group_name = 'shared_selected';

  insert into public.match_selection (response_id, selected_by)
  select r.id, v_entraineur_id
  from public.response r
  where r.match_id = v_match_friendly_id;
end $$;

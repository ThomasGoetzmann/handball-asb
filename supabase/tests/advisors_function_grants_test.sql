-- Alertes advisors 2 à 4 (docs/supabase-advisors.md) : droits d'exécution et search_path figé.
begin;
select plan(14);

-- rls_auto_enable() n'existe qu'en production (créée par la plateforme) : vérifiée si présente.
select ok(
  not exists (
    select 1 from pg_proc p
    where p.pronamespace = 'public'::regnamespace and p.proname = 'rls_auto_enable'
      and (has_function_privilege('anon', p.oid, 'execute')
        or has_function_privilege('authenticated', p.oid, 'execute'))
  ),
  'ni anon ni un Utilisateur connecté ne peuvent appeler rls_auto_enable'
);

select ok(
  not has_function_privilege('anon', 'public.has_active_membership(uuid)', 'execute'),
  'anon ne peut pas appeler has_active_membership'
);
select ok(
  not has_function_privilege('anon', 'public.has_permission(uuid, text, uuid)', 'execute'),
  'anon ne peut pas appeler has_permission'
);
select ok(
  not has_function_privilege('anon', 'public.rdv_finished(uuid, uuid)', 'execute'),
  'anon ne peut pas appeler rdv_finished'
);
select ok(
  not has_function_privilege('anon', 'public.rdv_team_id(uuid, uuid)', 'execute'),
  'anon ne peut pas appeler rdv_team_id'
);
select ok(
  not has_function_privilege('anon', 'public.response_match_team_id(uuid)', 'execute'),
  'anon ne peut pas appeler response_match_team_id'
);

-- Les politiques RLS appellent ces fonctions avec les droits de l'Utilisateur connecté.
select ok(
  has_function_privilege('authenticated', 'public.has_active_membership(uuid)', 'execute'),
  'un Utilisateur connecté peut appeler has_active_membership'
);
select ok(
  has_function_privilege('authenticated', 'public.has_permission(uuid, text, uuid)', 'execute'),
  'un Utilisateur connecté peut appeler has_permission'
);
select ok(
  has_function_privilege('authenticated', 'public.rdv_finished(uuid, uuid)', 'execute'),
  'un Utilisateur connecté peut appeler rdv_finished'
);
select ok(
  has_function_privilege('authenticated', 'public.rdv_team_id(uuid, uuid)', 'execute'),
  'un Utilisateur connecté peut appeler rdv_team_id'
);
select ok(
  has_function_privilege('authenticated', 'public.response_match_team_id(uuid)', 'execute'),
  'un Utilisateur connecté peut appeler response_match_team_id'
);

-- Révoquer anon serait inutile si une politique visant anon (ou public) appelait ces fonctions.
select is_empty(
  $$select policyname from pg_policies
    where (coalesce(qual, '') || coalesce(with_check, ''))
          ~ '(has_active_membership|has_permission|rdv_finished|rdv_team_id|response_match_team_id)'
      and not roles <@ array['authenticated']::name[]$$,
  'aucune politique visant anon n''appelle une fonction d''aide RLS'
);

select ok(
  (select 'search_path=""' = any (p.proconfig)
     from pg_proc p
    where p.oid = 'public.prevent_admin_role_change()'::regprocedure),
  'prevent_admin_role_change a un search_path figé'
);
select ok(
  (select 'search_path=""' = any (p.proconfig)
     from pg_proc p
    where p.oid = 'public.stamp_responded_at()'::regprocedure),
  'stamp_responded_at a un search_path figé'
);

select * from finish();
rollback;

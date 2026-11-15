-- Alertes advisors 2 à 4 (docs/supabase-advisors.md).

-- rls_auto_enable() : fonction d'event trigger créée par la plateforme Supabase, absente des migrations
-- et de la stack locale. Rien ne doit l'appeler via /rest/v1/rpc/.
do $$
declare
  f regprocedure;
begin
  for f in
    select p.oid::regprocedure from pg_proc p
    where p.pronamespace = 'public'::regnamespace and p.proname = 'rls_auto_enable'
  loop
    execute format('revoke execute on function %s from public, anon, authenticated', f);
  end loop;
end;
$$;

-- Fonctions d'aide RLS : les politiques ne s'appliquent qu'à authenticated, anon n'a pas à les appeler.
-- anon est révoqué explicitement, `revoke from public` seul ne suffit pas (#117).
revoke execute on function public.has_active_membership(uuid) from public, anon;
revoke execute on function public.has_permission(uuid, text, uuid) from public, anon;
revoke execute on function public.rdv_finished(uuid, uuid) from public, anon;
revoke execute on function public.rdv_team_id(uuid, uuid) from public, anon;
revoke execute on function public.response_match_team_id(uuid) from public, anon;
grant execute on function public.has_active_membership(uuid) to authenticated;
grant execute on function public.has_permission(uuid, text, uuid) to authenticated;
grant execute on function public.rdv_finished(uuid, uuid) to authenticated;
grant execute on function public.rdv_team_id(uuid, uuid) to authenticated;
grant execute on function public.response_match_team_id(uuid) to authenticated;

-- Fonctions de trigger : corps déjà qualifiés (public.role, auth.role()), now() est dans pg_catalog.
alter function public.prevent_admin_role_change() set search_path = '';
alter function public.stamp_responded_at() set search_path = '';

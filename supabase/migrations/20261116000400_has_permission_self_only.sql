-- has_permission() ne répond plus que pour l'Utilisateur connecté (docs/supabase-advisors.md, point 3).
-- Appelable via /rest/v1/rpc/, elle laissait n'importe quel Utilisateur connecté demander les Rôles d'un autre.
-- Tous les appelants (politiques RLS, Edge Functions, PermissionChecker) passent déjà auth.uid() :
-- la signature est gardée pour ne pas réécrire les politiques, p_user_id ≠ auth.uid() renvoie false.
-- create or replace conserve les droits d'exécution posés par 20261116000000_advisors_function_grants.sql.
create or replace function public.has_permission(p_user_id uuid, p_permission_name text, p_team_id uuid default null)
returns boolean
language sql
stable
security definer
set search_path = public
as $$
  -- is not distinct from plutôt que = : renvoie false, pas null, sans session (auth.uid() null).
  select p_user_id is not distinct from auth.uid()
  and (
    exists (
      select 1
      from public.user_role ur
      join public.role_permission rp on rp.role_id = ur.role_id
      join public.permission p on p.id = rp.permission_id
      where ur.user_id = p_user_id
        and p.name = p_permission_name
    )
    or exists (
      select 1
      from public.membership m
      join public.role_permission rp on rp.role_id = m.role_id
      join public.permission p on p.id = rp.permission_id
      where m.user_id = p_user_id
        and m.end_date is null
        and p.name = p_permission_name
        and (p_team_id is null or m.team_id = p_team_id)
    )
  );
$$;

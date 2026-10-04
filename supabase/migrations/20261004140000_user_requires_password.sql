-- Remplace user_has_password (migration 20261004120000, jamais utilisée en production) : tester
-- `encrypted_password <> ''` est faux sur Supabase hébergé, où GoTrue pose un hash aléatoire sur
-- TOUS les comptes créés sans mot de passe (create-user, admin.createUser) — tous les comptes
-- auraient été « protégés ». La protection est donc un marqueur explicite, posé à la main avec le
-- mot de passe (ADR 0002) : `raw_app_meta_data.password_required = true`. `raw_app_meta_data` n'est
-- modifiable que côté serveur (contrairement à `raw_user_meta_data`, que l'Utilisateur écrit lui-même).
drop function if exists public.user_has_password(text);

create or replace function public.user_requires_password(p_email text)
returns boolean
language sql
security definer
set search_path = ''
as $$
  select coalesce(
    (select au.raw_app_meta_data ->> 'password_required' = 'true'
       from auth.users au
      where lower(au.email) = lower(p_email)),
    false
  )
$$;

-- Seul service_role (Edge Function) doit pouvoir l'appeler : sinon n'importe qui avec la clé anon
-- pourrait énumérer quels comptes sont protégés. anon/authenticated sont révoqués explicitement,
-- `revoke from public` seul ne suffit pas (même piège que anonymize_season_responses, #117).
revoke execute on function public.user_requires_password(text) from public, anon, authenticated;
grant execute on function public.user_requires_password(text) to service_role;

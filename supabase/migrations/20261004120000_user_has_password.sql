-- Connexion par mot de passe facultatif (ADR 0002) : l'Edge Function login doit savoir
-- si un compte a un mot de passe pour refuser l'email seul. GoTrue ne l'expose pas via son API admin.
-- `encrypted_password` est vide ('') pour un compte sans mot de passe (créé par admin.createUser
-- sans password) ; on ne renvoie jamais le hash, seulement un booléen.
create or replace function public.user_has_password(p_email text)
returns boolean
language sql
security definer
set search_path = ''
as $$
  select coalesce(
    (select au.encrypted_password is not null and au.encrypted_password <> ''
       from auth.users au
      where lower(au.email) = lower(p_email)),
    false
  )
$$;

-- Seul service_role (Edge Function) doit pouvoir l'appeler : sinon n'importe qui avec la clé anon
-- pourrait énumérer quels comptes sont protégés. anon/authenticated sont révoqués explicitement,
-- `revoke from public` seul ne suffit pas (même piège que anonymize_season_responses, #117).
revoke execute on function public.user_has_password(text) from public, anon, authenticated;
grant execute on function public.user_has_password(text) to service_role;

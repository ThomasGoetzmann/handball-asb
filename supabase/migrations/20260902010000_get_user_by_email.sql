-- RPC pour récupérer l'user_id par email (utilisée par le script send-test-push.sh, issue #101).
create or replace function public.get_user_by_email(p_email text)
returns table (id uuid) as $$
  select au.id
  from auth.users au
  where au.email = p_email
$$ language sql security definer;

-- Toute personne authentifiée peut l'appeler (safe : elle retourne juste l'id).
alter function public.get_user_by_email(text) owner to postgres;
grant execute on function public.get_user_by_email(text) to authenticated;

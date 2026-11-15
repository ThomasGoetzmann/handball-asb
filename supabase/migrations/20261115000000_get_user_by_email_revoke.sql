-- get_user_by_email lit auth.users : appelable par anon/authenticated, elle permettait à n'importe qui
-- de savoir si un email a un compte. Seule l'Edge Function send-test-reminder l'utilise, en service_role.
-- anon/authenticated sont révoqués explicitement, `revoke from public` seul ne suffit pas (#117).
alter function public.get_user_by_email(text) set search_path = '';
revoke execute on function public.get_user_by_email(text) from public, anon, authenticated;
grant execute on function public.get_user_by_email(text) to service_role;

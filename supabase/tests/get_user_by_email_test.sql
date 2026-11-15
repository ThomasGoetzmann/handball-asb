-- get_user_by_email lit auth.users en security definer : seul service_role doit pouvoir l'appeler,
-- sinon n'importe qui avec la clé anon pourrait savoir si un email a un compte.
begin;
select plan(4);

select ok(
  not has_function_privilege('anon', 'public.get_user_by_email(text)', 'execute'),
  'anon ne peut pas appeler get_user_by_email'
);

select ok(
  not has_function_privilege('authenticated', 'public.get_user_by_email(text)', 'execute'),
  'un Utilisateur connecté ne peut pas appeler get_user_by_email'
);

select ok(
  has_function_privilege('service_role', 'public.get_user_by_email(text)', 'execute'),
  'service_role peut appeler get_user_by_email (Edge Function send-test-reminder)'
);

select ok(
  (select 'search_path=""' = any (p.proconfig)
     from pg_proc p
    where p.oid = 'public.get_user_by_email(text)'::regprocedure),
  'get_user_by_email a un search_path figé'
);

select * from finish();
rollback;

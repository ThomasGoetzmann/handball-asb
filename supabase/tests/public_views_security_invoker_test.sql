-- Une vue sans `security_invoker` s'exécute avec les droits de son propriétaire et contourne donc
-- la RLS des tables qu'elle lit : avec les droits Supabase par défaut, `anon` la lisait en entier
-- (cas de l'ex-vue `unanswered_response`). Toute vue du schéma public doit être en security_invoker.
begin;
select plan(1);

select is_empty(
  $$
    select c.relname::text
    from pg_class c
    join pg_namespace n on n.oid = c.relnamespace
    where n.nspname = 'public'
      and c.relkind in ('v', 'm')
      and not coalesce('security_invoker=true' = any (c.reloptions), false)
  $$,
  'aucune vue du schéma public ne contourne la RLS (security_invoker absent)'
);

select * from finish();
rollback;

-- Alerte advisor 10 (docs/supabase-advisors.md) : index des clés étrangères.
begin;
select plan(2);

-- Même règle que l'advisor unindexed_foreign_keys : un index dont les premières colonnes sont celles de la clé.
select is_empty(
  $$
    select c.conrelid::regclass::text || '.' || c.conname
    from pg_constraint c
    where c.contype = 'f'
      and c.connamespace = 'public'::regnamespace
      and not exists (
        select 1 from pg_index i
        where i.indrelid = c.conrelid
          and (i.indkey::int2[])[0:cardinality(c.conkey) - 1] = c.conkey
      )
  $$,
  'chaque clé étrangère du schéma public a un index qui commence par ses colonnes'
);

select hasnt_index(
  'public', 'season_anonymization', 'season_anonymization_season_start_date_idx',
  'l''index inutilisé sur season_anonymization.season_start_date est supprimé'
);

select * from finish();
rollback;

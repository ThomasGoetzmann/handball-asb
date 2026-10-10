-- Notification de Sélection (issue #203, CONTEXT.md) : les Joueurs actuellement informés d'être
-- Sélectionnés sur un Match. Sert à ne notifier que la différence à chaque clic sur
-- « Notifier les joueurs », et de verrou anti-doublon (insert on conflict do nothing).
--
-- RLS activée sans aucune policy : seule l'Edge Function notify-selection (service_role) y accède,
-- jamais un Utilisateur connecté.
create table public.selection_notification (
  match_id uuid not null references public.match (id) on delete cascade,
  user_id uuid not null references public."user" (id) on delete cascade,
  notified_at timestamptz not null default now(),
  primary key (match_id, user_id)
);

alter table public.selection_notification enable row level security;

-- Les lignes lient un Utilisateur à un Match : purgées avec le reste lors de l'Anonymisation de la
-- Saison du Match (même fonction que migration 20260905221038, ce bloc en plus).
create or replace function public.anonymize_season_responses(p_season_start date, p_performed_by uuid)
returns integer
language plpgsql
security definer
set search_path = public
as $$
declare
  v_season_end date := (p_season_start + interval '1 year')::date;
  v_current_season_start date := public.season_start_date(now());
  v_anonymized_count integer;
begin
  if p_season_start >= v_current_season_start then
    raise exception 'La saison débutant le % n''est pas encore entièrement écoulée.', p_season_start;
  end if;

  with eligible as (
    select r.id, r.user_id
    from public.response r
    left join public.training t on t.id = r.training_id
    left join public.match m on m.id = r.match_id
    where r.user_id is not null
      and coalesce(t.starts_at, m.starts_at) at time zone 'UTC' >= p_season_start
      and coalesce(t.starts_at, m.starts_at) at time zone 'UTC' < v_season_end
  ),
  tokens as (
    -- distinct sur user_id d'abord : un seul gen_random_uuid() par personne, pas par ligne.
    select user_id, gen_random_uuid() as anon_token
    from (select distinct user_id from eligible) distinct_users
  )
  update public.response r
  set anon_token = tk.anon_token,
      user_id = null,
      entered_by_user_id = null
  from eligible e
  join tokens tk on tk.user_id = e.user_id
  where r.id = e.id;

  get diagnostics v_anonymized_count = row_count;

  -- match_selection ne concerne jamais l'Entraînement (CONTEXT.md § Sélection) : jointure directe
  -- response -> match, pas besoin du coalesce(training/match) utilisé ci-dessus pour `response`.
  update public.match_selection ms
  set selected_by = null
  from public.response r
  join public.match m on m.id = r.match_id
  where ms.response_id = r.id
    and ms.selected_by is not null
    and m.starts_at at time zone 'UTC' >= p_season_start
    and m.starts_at at time zone 'UTC' < v_season_end;

  delete from public.selection_notification sn
  using public.match m
  where m.id = sn.match_id
    and m.starts_at at time zone 'UTC' >= p_season_start
    and m.starts_at at time zone 'UTC' < v_season_end;

  insert into public.season_anonymization (season_start_date, performed_by)
  values (p_season_start, p_performed_by);

  return v_anonymized_count;
end;
$$;

revoke all on function public.anonymize_season_responses(date, uuid) from public;
grant execute on function public.anonymize_season_responses(date, uuid) to service_role;
revoke execute on function public.anonymize_season_responses(date, uuid) from anon, authenticated;

-- Anonymisation RGPD de match_selection.selected_by (issue #131, résolution #96) — le gap laissé
-- ouvert par la migration season_anonymization.sql (issue #117) au moment où `match_selection`
-- n'existait pas encore (issue #119).
--
-- selected_by identifie l'Entraîneur/Admin ayant *constitué* la Sélection, pas le Joueur
-- sélectionné (celui-ci reste traçable via response_id -> response.user_id, anonymisé
-- séparément). Aucune fonctionnalité connue ne compte par Entraîneur-ayant-sélectionné : mis à
-- NULL directement, sans anon_token (à la différence de response.user_id).
alter table public.match_selection alter column selected_by drop not null;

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

  insert into public.season_anonymization (season_start_date, performed_by)
  values (p_season_start, p_performed_by);

  return v_anonymized_count;
end;
$$;

revoke all on function public.anonymize_season_responses(date, uuid) from public;
grant execute on function public.anonymize_season_responses(date, uuid) to service_role;
revoke execute on function public.anonymize_season_responses(date, uuid) from anon, authenticated;

-- Colonne « Autre » de l'écran Statistiques : les Matchs créés à la main (amical, coupe, Tournoi…)
-- sortent des colonnes de Sélections par Compétition et sont regroupés dans `other_selections`
-- (null si aucun sur la Saison). Le Match FFHB modifié reste compté dans sa Compétition.
-- Le type de retour change : drop + create plutôt que create or replace.

drop function public.get_attendance_stats(uuid, date);

create function public.get_attendance_stats(p_team_id uuid, p_start_month date default null)
returns table (
  user_id uuid,
  display_name text,
  present_training_count integer,
  total_training_count integer,
  responded_rdv_count integer,
  total_rdv_count integer,
  selections jsonb,
  other_selections jsonb
)
language sql
stable
set search_path = public
as $$
  with season as (
    select make_timestamptz(
      extract(year from now() at time zone 'UTC')::int
        - case when extract(month from now() at time zone 'UTC') >= 7 then 0 else 1 end,
      7, 1, 0, 0, 0, 'UTC') as season_start
  ),
  bounds as (
    select
      s.season_start,
      greatest(s.season_start, coalesce(p_start_month::timestamp at time zone 'UTC', s.season_start)) as window_start,
      now() as now_ts
    from season s
  ),
  players as (
    select distinct m.user_id
    from public.membership m
    join public.role r on r.id = m.role_id
    where m.team_id = p_team_id and r.name = 'player' and m.end_date is null
  ),
  past_trainings as (
    select t.id
    from public.training t, bounds b
    where t.team_id = p_team_id and not t.cancelled
      and t.starts_at >= b.window_start and t.starts_at < b.now_ts
  ),
  past_matches as (
    select m.id
    from public.match m, bounds b
    where m.team_id = p_team_id and not m.cancelled
      and m.starts_at >= b.window_start and m.starts_at < b.now_ts
  ),
  season_matches as (
    select m.id, m.competition_id, m.source
    from public.match m, bounds b
    where m.team_id = p_team_id and not m.cancelled
      and (m.starts_at is null or m.starts_at >= b.season_start)
  ),
  competition_columns as (
    select c.id, c.label, count(sm.id)::int as known_match_count
    from public.competition c
    join season_matches sm on sm.competition_id = c.id
    where c.team_id = p_team_id and sm.source <> 'manual'
    group by c.id, c.label
  )
  select
    pl.user_id,
    coalesce(u.display_name, '?'),
    (select count(*)::int from public.response r
       join past_trainings pt on pt.id = r.training_id
       where r.user_id = pl.user_id and r.value = 'present'),
    (select count(*)::int from past_trainings),
    (select count(*)::int from public.response r
       where r.user_id = pl.user_id
         and (r.training_id in (select id from past_trainings) or r.match_id in (select id from past_matches))),
    (select count(*)::int from past_trainings) + (select count(*)::int from past_matches),
    coalesce((
      select jsonb_agg(
        jsonb_build_object(
          'competition_id', cc.id,
          'label', cc.label,
          'selection_count', (
            select count(*)::int from public.match_selection ms
            join public.response r on r.id = ms.response_id
            join season_matches sm on sm.id = r.match_id
            where r.user_id = pl.user_id and sm.competition_id = cc.id and sm.source <> 'manual'),
          'known_match_count', cc.known_match_count)
        -- Championnats de l'Équipe (libellé commençant par son nom) avant les autres Compétitions.
        order by (case when starts_with(cc.label, (select tm.name from public.team tm where tm.id = p_team_id)) then 0 else 1 end),
                 cc.label collate "C")
      from competition_columns cc), '[]'::jsonb),
    (select jsonb_build_object(
       'selection_count', (
         select count(*)::int from public.match_selection ms
         join public.response r on r.id = ms.response_id
         join season_matches sm on sm.id = r.match_id
         where r.user_id = pl.user_id and sm.source = 'manual'),
       'known_match_count', count(*)::int)
     from season_matches sm
     where sm.source = 'manual'
     having count(*) > 0)
  from players pl
  left join public."user" u on u.id = pl.user_id
  order by coalesce(u.display_name, '?') collate "C";
$$;

grant execute on function public.get_attendance_stats(uuid, date) to authenticated;

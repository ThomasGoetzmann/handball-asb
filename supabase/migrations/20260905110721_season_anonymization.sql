-- Anonymisation RGPD des Saisons passées (Match + Entraînement), issue #117 — résolution issue #96.
--
-- Saison : 1er juillet → 30 juin suivant (CONTEXT.md § Saison), calculée en UTC pour rester
-- cohérente avec `Season.StartDateFor` côté C# (issue #117/#121 : point de calcul unique par
-- runtime, celui-ci pour le côté Postgres/Edge Function, `Season` pour le côté Blazor).
--
-- `match_selection.selected_by` (mentionné dans la résolution #96) n'est pas traité ici : cette
-- table n'existe pas encore (issue #119, non implémentée) — rien à anonymiser de ce côté pour l'instant.

create function public.season_start_date(p_at timestamptz)
returns date
language sql
immutable
as $$
  select case
    when extract(month from p_at at time zone 'UTC') >= 7
      then make_date(extract(year from p_at at time zone 'UTC')::int, 7, 1)
    else make_date(extract(year from p_at at time zone 'UTC')::int - 1, 7, 1)
  end;
$$;

-- `anon_token` : un jeton aléatoire par personne distincte, posé uniquement à l'Anonymisation
-- (voir anonymize_season_responses ci-dessous), en même temps que user_id/entered_by_user_id
-- sont mis à NULL. Stable seulement pour l'exécution qui l'a posé (CONTEXT.md § Anonymisation) —
-- volontairement sans table de correspondance, donc sans FK.
alter table public.response add column anon_token uuid;

-- `season_anonymization` — une ligne par exécution, pour l'audit (CONTEXT.md § Anonymisation).
create table public.season_anonymization (
  id uuid primary key default gen_random_uuid(),
  season_start_date date not null,
  performed_by uuid not null references public."user" (id),
  performed_at timestamptz not null default now()
);

create index on public.season_anonymization (season_start_date);

alter table public.season_anonymization enable row level security;

-- Lecture réservée à l'Admin (section Anonymisation de l'écran Membres). Pas de policy
-- d'écriture : la seule voie d'insertion est anonymize_season_responses (service_role, plus bas),
-- jamais directement par un authenticated.
create policy "season_anonymization_select_admin" on public.season_anonymization
  for select to authenticated
  using (public.is_admin());

-- Exécute l'Anonymisation d'une Saison passée : un jeton par personne distincte (regroupée par
-- user_id, pas par entered_by_user_id — CONTEXT.md), appliqué à toutes ses Réponses (Match et
-- Entraînement) de la Saison, user_id/entered_by_user_id mis à NULL, puis une ligne d'audit.
-- Effet de bord accepté : le trigger response_stamp_responded_at (migration initiale) resynchronise
-- responded_at à l'heure de cette exécution, comme pour toute autre écriture de `response`.
-- SECURITY DEFINER + grant service_role uniquement (plus bas) : c'est ce qui permet de sortir
-- des contraintes RLS normales de `response` (qui n'autorisent jamais de mettre son propre
-- user_id à NULL) — appelée uniquement par l'Edge Function season-anonymization, jamais
-- directement par un client authenticated. Revérifie elle-même l'éligibilité de la Saison
-- (jamais la Saison en cours, CONTEXT.md) : ceinture + bretelles, même logique que le trigger
-- is_admin (section 3.1 de la migration initiale).
create function public.anonymize_season_responses(p_season_start date, p_performed_by uuid)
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

  insert into public.season_anonymization (season_start_date, performed_by)
  values (p_season_start, p_performed_by);

  return v_anonymized_count;
end;
$$;

revoke all on function public.anonymize_season_responses(date, uuid) from public;
grant execute on function public.anonymize_season_responses(date, uuid) to service_role;

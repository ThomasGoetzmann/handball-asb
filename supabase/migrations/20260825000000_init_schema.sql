-- Migration initiale : schéma Postgres + RLS pour la v1.
-- Ticket : https://github.com/ThomasGoetzmann/handball-asb/issues/17
-- Référence : docs/spec-technique-v1.md §3 (schéma détaillé).
--
-- Migration additive uniquement (spec §8) : ne jamais modifier ce fichier une
-- fois appliqué en prod, ajouter une nouvelle migration à la place.
--
-- Convention : cette migration est prévue pour être collée dans le SQL Editor
-- du dashboard Supabase (pas de Supabase CLI installé pour l'instant — voir
-- spec §8 "migrations manuelles"). Le fichier est versionné ici pour garder
-- une trace lisible, dans le layout standard attendu par la Supabase CLI
-- (supabase/migrations/) si on l'adopte plus tard.

create extension if not exists pgcrypto; -- gen_random_uuid()

-- ════════════════════════════════════════════════════════════════════════
-- 1. Tables
-- ════════════════════════════════════════════════════════════════════════

-- `user` — 1:1 avec auth.users (pattern standard Supabase, pas de table
-- `profiles` séparée). is_admin ne doit JAMAIS être modifiable via l'app
-- (décision #10/spec §9) — appliqué en RLS ci-dessous ET par un trigger
-- (ceinture + bretelles, voir section 3).
create table public."user" (
  id uuid primary key references auth.users (id) on delete cascade,
  is_admin boolean not null default false,
  display_name text not null unique
);

-- `team` — écriture strictement manuelle (migration), jamais via l'app.
create table public.team (
  id uuid primary key default gen_random_uuid(),
  name text not null
);

-- `competition` — idem `team`, une Équipe peut en avoir plusieurs (SM1/SM2).
create table public.competition (
  id uuid primary key default gen_random_uuid(),
  team_id uuid not null references public.team (id),
  label text not null,
  ffhb_url text
);

-- `recurring_slot` — une ligne par créneau hebdomadaire (ex. mardi + jeudi
-- 20h00-22h00). start_time/end_time renommés depuis la colonne unique
-- `time` du spec initial — un Entraînement a besoin d'une heure de fin pour
-- calculer `training.ends_at` (voir plus bas).
create table public.recurring_slot (
  id uuid primary key default gen_random_uuid(),
  team_id uuid not null references public.team (id),
  weekday smallint not null check (weekday between 0 and 6), -- 0 = dimanche (EXTRACT(DOW))
  start_time time not null, -- heure locale Europe/Paris
  end_time time not null,
  check (end_time > start_time)
);

-- `membership` — retrait = marquage end_date, jamais de suppression physique
-- (aucune policy DELETE n'est créée plus bas : impossible via l'app).
create table public.membership (
  id uuid primary key default gen_random_uuid(),
  user_id uuid not null references public."user" (id),
  team_id uuid not null references public.team (id),
  role text not null check (role in ('player', 'coach')),
  start_date date not null default current_date,
  end_date date, -- null = active
  unique (user_id, team_id, role)
);

-- `training` — Entraînement daté ; occurrences virtuelles non stockées.
-- ends_at : pour source=auto_slot, dérivé de recurring_slot.end_time à la
-- matérialisation ; pour source=manual, saisi par l'Entraîneur/Admin.
create table public.training (
  id uuid primary key default gen_random_uuid(),
  team_id uuid not null references public.team (id),
  starts_at timestamptz not null,
  ends_at timestamptz not null,
  source text not null check (source in ('auto_slot', 'manual')),
  cancelled boolean not null default false,
  unique (team_id, starts_at),
  check (ends_at > starts_at)
);

-- `match` — ext_match_id = ext_rencontreId FFHB, unique sur toute la
-- plateforme FFHB (nullable : un Match créé manuellement n'en a pas).
create table public.match (
  id uuid primary key default gen_random_uuid(),
  team_id uuid not null references public.team (id),
  competition_id uuid not null references public.competition (id),
  starts_at timestamptz, -- null = pas encore fixée (pas encore un Rdv)
  opponent text,
  is_home boolean,
  location text,
  ext_match_id text unique,
  source text not null check (source in ('ffhb_scraping', 'manual'))
);

-- `training_cancellation` — une ligne par plage annulée pour une Équipe.
create table public.training_cancellation (
  id uuid primary key default gen_random_uuid(),
  team_id uuid not null references public.team (id),
  start_date date not null,
  end_date date not null,
  reason text not null default 'Entraînement annulé',
  created_by uuid not null references public."user" (id)
);

-- `response` — 2 valeurs seulement, "Sans réponse" = absence de ligne.
-- entered_by_user_id NULL = auto-déclaré ; renseigné = saisi par un tiers
-- (Entraîneur/Admin) pour le compte de user_id.
-- responded_at : horodatage de la dernière écriture réelle de cette Réponse
-- (création ou changement de valeur), pour retracer quand la personne a
-- effectivement répondu. Toujours resynchronisé par le trigger de la
-- section 3 avec l'heure serveur — jamais une valeur fournie par le client.
create table public.response (
  id uuid primary key default gen_random_uuid(),
  user_id uuid not null references public."user" (id),
  training_id uuid references public.training (id),
  match_id uuid references public.match (id),
  value text not null check (value in ('present', 'absent')),
  entered_by_user_id uuid references public."user" (id),
  responded_at timestamptz not null default now(),
  check (
    (training_id is not null and match_id is null)
    or (training_id is null and match_id is not null)
  ),
  unique (user_id, training_id),
  unique (user_id, match_id)
);

-- `invitation` — un seul couple (Équipe, Rôle) par ligne ; pas de mot de
-- passe, pas d'email envoyé par l'app (voir Edge Function, ticket #25).
-- Clé par email (pas par user_id) car la personne invitée n'a généralement
-- pas encore de compte au moment de l'invitation (public.user/auth.users
-- n'existent qu'après sa première connexion, spec §5.2) — un email est le
-- seul identifiant stable disponible à cet instant. claimed_by_user_id
-- reste nullable et n'est renseigné qu'une fois, au moment de la
-- réclamation (§5.2 étape 3), pour tracer qui a effectivement rejoint —
-- sans remplacer `membership`, qui reste la source de vérité de
-- l'appartenance.
create table public.invitation (
  id uuid primary key default gen_random_uuid(),
  email text not null,
  team_id uuid not null references public.team (id),
  role text not null check (role in ('player', 'coach')),
  invited_display_name text not null,
  status text not null default 'pending' check (status in ('pending', 'accepted', 'revoked')),
  claimed_by_user_id uuid references public."user" (id)
);

-- Index de support pour les jointures RLS/lectures fréquentes.
create index on public.competition (team_id);
create index on public.recurring_slot (team_id);
create index on public.membership (user_id);
create index on public.membership (team_id);
create index on public.training (team_id);
create index on public.match (team_id);
create index on public.match (competition_id);
create index on public.training_cancellation (team_id);
create index on public.response (user_id);
create index on public.response (training_id);
create index on public.response (match_id);
create index on public.invitation (team_id);
create index on public.invitation (email);

-- ════════════════════════════════════════════════════════════════════════
-- 2. Vue `unanswered_response`
-- ════════════════════════════════════════════════════════════════════════
-- Jointure Adhésions actives ⟕ Réponses pour lister les non-répondants sans
-- anti-join manuel côté appli (spec §3.1). Le spec ne précise pas la forme
-- exacte : hypothèse retenue ici — une ligne par (Adhésion active, Rdv) où
-- aucune Réponse n'existe encore ; l'appli filtre ensuite par
-- training_id/match_id pour un Rdv donné (pas de filtre de date ici, ce
-- serait de la logique métier). À revoir si l'usage réel s'avère différent.
create view public.unanswered_response as
select
  m.user_id,
  t.id as training_id,
  null::uuid as match_id,
  m.team_id
from public.membership m
join public.training t on t.team_id = m.team_id
left join public.response r on r.training_id = t.id and r.user_id = m.user_id
where m.end_date is null
  and r.id is null
union all
select
  m.user_id,
  null::uuid as training_id,
  mt.id as match_id,
  m.team_id
from public.membership m
join public.match mt on mt.team_id = m.team_id
left join public.response r on r.match_id = mt.id and r.user_id = m.user_id
where m.end_date is null
  and r.id is null;

-- ════════════════════════════════════════════════════════════════════════
-- 3. Triggers d'intégrité
-- ════════════════════════════════════════════════════════════════════════

-- 3.1 Garde-fou is_admin (décision #10 / spec §9).
-- is_admin=true doit rester une opération manuelle en base, jamais via
-- l'app — même pour un Admin agissant depuis l'app. Ceinture (ce trigger)
-- + bretelles (aucune policy RLS n'autorise à modifier is_admin, voir plus
-- bas) : seule une connexion service_role (dashboard/SQL Editor, scraper,
-- Edge Function) peut passer ce trigger.
create function public.prevent_is_admin_change()
returns trigger
language plpgsql
as $$
begin
  if (tg_op = 'update' and new.is_admin is distinct from old.is_admin)
     or (tg_op = 'insert' and new.is_admin is true) then
    if coalesce(auth.role(), 'service_role') <> 'service_role' then
      raise exception 'is_admin ne peut être modifié que manuellement (service_role), jamais via l''app';
    end if;
  end if;
  return new;
end;
$$;

create trigger user_is_admin_guard
before insert or update on public."user"
for each row execute function public.prevent_is_admin_change();

-- 3.2 Horodatage responded_at.
-- responded_at doit refléter l'heure serveur réelle de la dernière écriture
-- de la Réponse (création ou changement de valeur), jamais une valeur
-- fournie par le client (evite qu'un client retardé/mal réglé fausse la
-- traçabilité) — écrasée à chaque INSERT/UPDATE, y compris si le client
-- essaie d'en fournir une.
create function public.stamp_responded_at()
returns trigger
language plpgsql
as $$
begin
  new.responded_at = now();
  return new;
end;
$$;

create trigger response_stamp_responded_at
before insert or update on public.response
for each row execute function public.stamp_responded_at();

-- ════════════════════════════════════════════════════════════════════════
-- 4. Fonctions utilitaires RLS (SECURITY DEFINER : lecture ciblée
--    uniquement, pas de logique métier — évite la récursion RLS en lisant
--    `user`/`membership` sans être soumis à leurs propres policies).
-- ════════════════════════════════════════════════════════════════════════

create function public.is_admin()
returns boolean
language sql
stable
security definer
set search_path = public
as $$
  select coalesce((select is_admin from public."user" where id = auth.uid()), false);
$$;

create function public.has_active_membership(p_team_id uuid, p_role text default null)
returns boolean
language sql
stable
security definer
set search_path = public
as $$
  select exists (
    select 1 from public.membership
    where user_id = auth.uid()
      and team_id = p_team_id
      and end_date is null
      and (p_role is null or role = p_role)
  );
$$;

-- Résout le team_id d'une Réponse via son Entraînement ou son Match
-- (exactement un des deux est non-null, contrainte CHECK sur `response`).
create function public.rdv_team_id(p_training_id uuid, p_match_id uuid)
returns uuid
language sql
stable
security definer
set search_path = public
as $$
  select coalesce(
    (select team_id from public.training where id = p_training_id),
    (select team_id from public.match where id = p_match_id)
  );
$$;

-- ════════════════════════════════════════════════════════════════════════
-- 5. Row Level Security — policies structurelles uniquement (spec §3.3)
-- ════════════════════════════════════════════════════════════════════════
-- Principe : scope par Adhésion active, bypass total si is_admin. Aucune
-- table n'a de policy DELETE sauf `response` (annuler = supprimer la ligne,
-- spec CONTEXT.md) : training/match/membership/training_cancellation ne
-- sont jamais supprimés physiquement, y compris via l'app.

alter table public."user" enable row level security;
alter table public.team enable row level security;
alter table public.competition enable row level security;
alter table public.recurring_slot enable row level security;
alter table public.membership enable row level security;
alter table public.training enable row level security;
alter table public.match enable row level security;
alter table public.training_cancellation enable row level security;
alter table public.response enable row level security;
alter table public.invitation enable row level security;

-- `user` — pas dans la liste du §3.3, mais nécessaire pour afficher les
-- noms des coéquipiers (aucune donnée sensible hors is_admin, déjà gardé
-- par le trigger ci-dessus). Lecture ouverte à tout authentifié.
create policy "user_select_authenticated" on public."user"
  for select to authenticated
  using (true);

create policy "user_insert_self" on public."user"
  for insert to authenticated
  with check (id = auth.uid() and is_admin = false);

create policy "user_update_self_or_admin" on public."user"
  for update to authenticated
  using (id = auth.uid() or public.is_admin())
  with check (id = auth.uid() or public.is_admin());
  -- Cette policy ne protège pas is_admin en soi (id=auth.uid() suffit à passer
  -- le check même si is_admin est modifié) : c'est le trigger de la section 3,
  -- seul juge fiable (il voit OLD vs NEW), qui bloque le changement pour de
  -- vrai, quel que soit l'acteur RLS.

-- `team` — lecture scope Adhésion active ; écriture service_role uniquement
-- (aucune policy d'écriture = refusée pour anon/authenticated).
create policy "team_select_member" on public.team
  for select to authenticated
  using (
    public.is_admin()
    or exists (
      select 1 from public.membership
      where team_id = team.id and user_id = auth.uid() and end_date is null
    )
  );

-- `competition` — même règle que `team`.
create policy "competition_select_member" on public.competition
  for select to authenticated
  using (public.is_admin() or public.has_active_membership(team_id));

-- `recurring_slot` — lecture scope Adhésion active ; écriture Entraîneur/Admin.
create policy "recurring_slot_select_member" on public.recurring_slot
  for select to authenticated
  using (public.is_admin() or public.has_active_membership(team_id));

create policy "recurring_slot_write_coach" on public.recurring_slot
  for all to authenticated
  using (public.is_admin() or public.has_active_membership(team_id, 'coach'))
  with check (public.is_admin() or public.has_active_membership(team_id, 'coach'));

-- `membership` — lecture scope Adhésion active sur l'Équipe (y compris les
-- lignes retirées, end_date non null, pour l'historique) ; écriture
-- Entraîneur/Admin ; pas de DELETE (retrait = end_date, jamais supprimé).
create policy "membership_select_member" on public.membership
  for select to authenticated
  using (public.is_admin() or public.has_active_membership(team_id));

create policy "membership_insert_coach" on public.membership
  for insert to authenticated
  with check (public.is_admin() or public.has_active_membership(team_id, 'coach'));

create policy "membership_update_coach" on public.membership
  for update to authenticated
  using (public.is_admin() or public.has_active_membership(team_id, 'coach'))
  with check (public.is_admin() or public.has_active_membership(team_id, 'coach'));

-- `training` — lecture scope Adhésion active. Écriture :
--  - INSERT source=manual : Entraîneur/Admin (Rdv manuel, spec §3.2).
--  - INSERT source=auto_slot : tout membre actif de l'Équipe — c'est la
--    matérialisation "à la première Réponse" (spec §4), faite côté client
--    sans backend intermédiaire, donc par la session du répondant lui-même.
--  - UPDATE (annulation, correction d'un Rdv manuel) : Entraîneur/Admin
--    uniquement, quel que soit le `source` de la ligne.
--  - Pas de DELETE (jamais de suppression physique).
create policy "training_select_member" on public.training
  for select to authenticated
  using (public.is_admin() or public.has_active_membership(team_id));

create policy "training_insert_member_or_coach" on public.training
  for insert to authenticated
  with check (
    (source = 'manual' and (public.is_admin() or public.has_active_membership(team_id, 'coach')))
    or (source = 'auto_slot' and public.has_active_membership(team_id))
  );

create policy "training_update_coach" on public.training
  for update to authenticated
  using (public.is_admin() or public.has_active_membership(team_id, 'coach'))
  with check (public.is_admin() or public.has_active_membership(team_id, 'coach'));

-- `match` — lecture scope Adhésion active. Écriture (source=manual)
-- réservée Entraîneur/Admin ; le scraping écrit en service_role (hors RLS).
-- Pas de DELETE.
create policy "match_select_member" on public.match
  for select to authenticated
  using (public.is_admin() or public.has_active_membership(team_id));

create policy "match_insert_coach" on public.match
  for insert to authenticated
  with check (
    source = 'manual' and (public.is_admin() or public.has_active_membership(team_id, 'coach'))
  );

create policy "match_update_coach" on public.match
  for update to authenticated
  using (public.is_admin() or public.has_active_membership(team_id, 'coach'))
  with check (public.is_admin() or public.has_active_membership(team_id, 'coach'));

-- `training_cancellation` — absente de la liste de lecture du §3.3 (gap
-- comblé ici, voir note en tête de fichier) : lecture scope Adhésion
-- active, nécessaire pour exclure les plages annulées côté client (§4).
-- Écriture Entraîneur/Admin, auteur déduit (created_by = auth.uid()).
create policy "training_cancellation_select_member" on public.training_cancellation
  for select to authenticated
  using (public.is_admin() or public.has_active_membership(team_id));

create policy "training_cancellation_insert_coach" on public.training_cancellation
  for insert to authenticated
  with check (
    created_by = auth.uid()
    and (public.is_admin() or public.has_active_membership(team_id, 'coach'))
  );

create policy "training_cancellation_update_coach" on public.training_cancellation
  for update to authenticated
  using (public.is_admin() or public.has_active_membership(team_id, 'coach'))
  with check (public.is_admin() or public.has_active_membership(team_id, 'coach'));

create policy "training_cancellation_delete_coach" on public.training_cancellation
  for delete to authenticated
  using (public.is_admin() or public.has_active_membership(team_id, 'coach'));

-- `response` — lecture scope Adhésion active (visible à tous les Adhérents,
-- spec §7.3). Écriture : chacun sur sa propre ligne (entered_by_user_id
-- doit alors être NULL = auto-déclaré) ; Entraîneur/Admin peuvent écrire
-- pour un tiers (entered_by_user_id = leur propre id). DELETE = annuler sa
-- Réponse (ligne supprimée, spec CONTEXT.md), même acteurs que l'écriture.
create policy "response_select_member" on public.response
  for select to authenticated
  using (public.is_admin() or public.has_active_membership(public.rdv_team_id(training_id, match_id)));

create policy "response_insert_self_or_coach" on public.response
  for insert to authenticated
  with check (
    (user_id = auth.uid() and entered_by_user_id is null)
    or (
      user_id <> auth.uid()
      and entered_by_user_id = auth.uid()
      and (public.is_admin() or public.has_active_membership(public.rdv_team_id(training_id, match_id), 'coach'))
    )
  );

create policy "response_update_self_or_coach" on public.response
  for update to authenticated
  using (
    user_id = auth.uid()
    or public.is_admin()
    or public.has_active_membership(public.rdv_team_id(training_id, match_id), 'coach')
  )
  with check (
    (user_id = auth.uid() and entered_by_user_id is null)
    or (
      user_id <> auth.uid()
      and entered_by_user_id = auth.uid()
      and (public.is_admin() or public.has_active_membership(public.rdv_team_id(training_id, match_id), 'coach'))
    )
  );

create policy "response_delete_self_or_coach" on public.response
  for delete to authenticated
  using (
    user_id = auth.uid()
    or public.is_admin()
    or public.has_active_membership(public.rdv_team_id(training_id, match_id), 'coach')
  );

-- `invitation` — créée/révoquée par Entraîneur (sa propre Équipe)/Admin
-- (spec §5.3). Gap comblé ici (voir note en tête de fichier) : la personne
-- invitée doit aussi pouvoir LIRE et faire passer à 'accepted' (jamais
-- 'revoked') l'invitation qui porte son propre email — sans ça, la
-- réclamation à la connexion (§5.2, code appli, jamais de service_role
-- côté client) est impossible.
create policy "invitation_select_coach_or_invitee" on public.invitation
  for select to authenticated
  using (
    public.is_admin()
    or public.has_active_membership(team_id, 'coach')
    or email = (auth.jwt() ->> 'email')
  );

create policy "invitation_insert_coach" on public.invitation
  for insert to authenticated
  with check (public.is_admin() or public.has_active_membership(team_id, 'coach'));

create policy "invitation_update_coach_or_invitee_accept" on public.invitation
  for update to authenticated
  using (
    public.is_admin()
    or public.has_active_membership(team_id, 'coach')
    or (email = (auth.jwt() ->> 'email') and status = 'pending')
  )
  with check (
    public.is_admin()
    or public.has_active_membership(team_id, 'coach')
    or (
      email = (auth.jwt() ->> 'email')
      and status = 'accepted'
      and claimed_by_user_id = auth.uid()
    )
  );

-- Sélection d'un Match (issue #119, résolution issue #89) — le sous-ensemble des Réponses Présent
-- retenu par l'Entraîneur pour constituer l'équipe qui joue. Nouvelle table plutôt qu'une colonne
-- sur `response` : le concept est propre au Match (jamais à l'Entraînement), et le FK vers
-- `response.id` porte déjà l'essentiel de la contrainte "sélectionnable seulement si une Réponse
-- existe" (le reste, "seulement si Présent", est revalidé dans la policy d'insertion ci-dessous).

create table public.match_selection (
  id uuid primary key default gen_random_uuid(),
  response_id uuid not null unique references public.response (id) on delete cascade,
  selected_by uuid not null references public."user" (id),
  selected_at timestamptz not null default now()
);

-- Team du Match d'une Réponse donnée — utilisé par les policies ci-dessous, `match_selection`
-- n'a pas de team_id propre (accès seulement via response -> match).
create function public.response_match_team_id(p_response_id uuid)
returns uuid
language sql
stable
security definer
set search_path = public
as $$
  select m.team_id
  from public.response r
  join public.match m on m.id = r.match_id
  where r.id = p_response_id;
$$;

alter table public.match_selection enable row level security;

-- Lecture : tout Adhérent actif de l'Équipe, quel que soit son Rôle (spec #89 : visible
-- immédiatement par tous les Adhérents, pas de brouillon/publication séparée).
create policy "match_selection_select_member" on public.match_selection
  for select to authenticated
  using (public.is_admin() or public.has_active_membership(public.response_match_team_id(response_id)));

-- Écriture (insert/delete) : Entraîneur de l'Équipe ou Admin, mêmes acteurs que les autres actions
-- de gestion d'Équipe/Rdv (#89). "Figée une fois le Match passé" reste une convention applicative
-- (comme les Réponses/Entraînements passés déjà actés en v1), pas une contrainte RLS.
--
-- L'insertion revalide en plus que la Réponse visée est bien Présent : le FK seul ne le garantit
-- pas (il accepterait aussi une Réponse Absent).
create policy "match_selection_insert_coach" on public.match_selection
  for insert to authenticated
  with check (
    exists (select 1 from public.response r where r.id = match_selection.response_id and r.value = 'present')
    and (public.is_admin() or public.has_active_membership(public.response_match_team_id(response_id), 'coach'))
  );

-- La suppression applicative d'une Sélection quand sa Réponse redevient Absent (#89) est déclenchée
-- par le Joueur lui-même en changeant sa propre Réponse (MatchService.RespondAsync) : le
-- propriétaire de la Réponse doit donc pouvoir supprimer sa Sélection, pas seulement le Coach/Admin
-- — même schéma que response_delete_self_or_coach.
create policy "match_selection_delete_coach_or_self" on public.match_selection
  for delete to authenticated
  using (
    exists (select 1 from public.response r where r.id = match_selection.response_id and r.user_id = auth.uid())
    or public.is_admin()
    or public.has_active_membership(public.response_match_team_id(response_id), 'coach')
  );

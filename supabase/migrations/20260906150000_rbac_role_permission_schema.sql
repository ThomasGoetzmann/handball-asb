-- RBAC : migration atomique vers rôles/permissions configurables en base.
-- Ticket : https://github.com/ThomasGoetzmann/handball-asb/issues/155
-- Conception : issue #145 (résolution) + docs/adr/0001-rbac-role-permission-schema.md.
--
-- Migration atomique assumée (pas d'expand-contract étalé, décision actée) : crée le nouveau
-- modèle, backfille depuis l'ancien, réécrit toutes les policies RLS pour passer par
-- has_permission(), puis supprime l'ancien modèle (membership.role, user.is_admin) dans le même
-- fichier — aucune fenêtre intermédiaire où les deux modèles coexistent en prod.
--
-- Non-régression stricte (exigence de Thomas, #145) : chaque Utilisateur garde exactement les
-- mêmes droits effectifs après migration, à deux exceptions explicitement décidées dans la
-- résolution #145 — l'Admin n'est plus listé sur `gerer_selection_match` ni `renseigner_presence`
-- (avant : bypass total via is_admin()). Voir supabase/tests/rbac_*.sql pour la suite TDD qui
-- valide cette équivalence.

-- ════════════════════════════════════════════════════════════════════════
-- 1. Tables role / permission / role_permission / user_role
-- ════════════════════════════════════════════════════════════════════════

-- `role` — scope_type distingue les Rôles portés par une Adhésion (équipe : Joueur/Entraîneur)
-- des Rôles globaux au Club (Bénévole/Responsable/Admin, portés par `user_role`). `name` est la
-- valeur technique déjà utilisée par l'appli (ex-colonne `membership.role`) — pas le libellé
-- français, cohérent avec le reste du schéma (`training.source`, `response.value`, etc.).
create table public.role (
  id uuid primary key default gen_random_uuid(),
  name text not null unique,
  scope_type text not null check (scope_type in ('equipe', 'club'))
);

-- `permission` — name en français (issue #155/#145, valeurs actées telles quelles : support d'un
-- futur écran d'administration Rôles/Permissions). category regroupe l'affichage de cet écran.
create table public.permission (
  id uuid primary key default gen_random_uuid(),
  name text not null unique,
  category text not null,
  description text not null
);

-- `role_permission` — grille Rôle → Permission (résolution #145). Pas de `parent_role_id`
-- (Responsable sur-ensemble de Bénévole dupliqué à plat, ADR-0001 "options écartées") : un seul
-- cas sur 5 Rôles ne justifie pas un mécanisme d'héritage générique.
create table public.role_permission (
  role_id uuid not null references public.role (id),
  permission_id uuid not null references public.permission (id),
  primary key (role_id, permission_id)
);

-- `user_role` — Rôles globaux au Club (Bénévole/Responsable/Admin), remplace `user.is_admin`.
-- Pas d'Adhésion associée (ADR-0001) : un Bénévole/Responsable/Admin "pur" n'a jamais besoin
-- d'appartenir à une Équipe pour porter ce Rôle.
create table public.user_role (
  id uuid primary key default gen_random_uuid(),
  user_id uuid not null references public."user" (id),
  role_id uuid not null references public.role (id),
  unique (user_id, role_id)
);

create index on public.user_role (user_id);

-- ════════════════════════════════════════════════════════════════════════
-- 2. Seed — 5 Rôles, 10 Permissions, grille role_permission (résolution #145)
-- ════════════════════════════════════════════════════════════════════════

insert into public.role (name, scope_type) values
  ('player', 'equipe'),   -- Joueur
  ('coach', 'equipe'),    -- Entraîneur
  ('volunteer', 'club'),  -- Bénévole
  ('manager', 'club'),    -- Responsable
  ('admin', 'club');      -- Admin

insert into public.permission (name, category, description) values
  ('gerer_rdv', 'Equipe', 'Créer/modifier/annuler/supprimer un Rdv (Entraînement/Match) de l''Équipe'),
  ('gerer_selection_match', 'Equipe', 'Sélectionner/retirer les joueurs présents pour un Match de l''Équipe'),
  ('gerer_adhesions', 'Equipe', 'Attribuer/retirer le Rôle Joueur/Entraîneur d''un Utilisateur sur l''Équipe'),
  ('voir_statistiques', 'Equipe', 'Voir les statistiques de présence de l''Équipe'),
  ('renseigner_presence', 'Equipe', 'Marquer sa propre Réponse (Présent/Absent) à un Rdv — strictement personnel, non transférable'),
  ('creer_joueur', 'Utilisateur', 'Créer un nouvel Utilisateur + Adhésion Joueur, scopé à l''Équipe de l''Entraîneur'),
  ('saisir_reponse_tiers', 'Utilisateur', 'Saisir/corriger la Réponse d''un tiers à un Rdv, sans limite de temps'),
  ('gerer_utilisateurs', 'Utilisateur', 'Bloquer/débloquer un Utilisateur, modifier le nom d''affichage d''un tiers — global, tout le Club'),
  ('declencher_scraper', 'Administration', 'Déclencher/consulter l''historique du scraper FFHB'),
  ('anonymiser_saison', 'Administration', 'Anonymiser les Réponses (RGPD) d''une Saison');

-- Grille role_permission (résolution #145). Notable : Admin n'a ni gerer_selection_match (décision
-- de coaching, pas d'administration) ni renseigner_presence (action propre au Joueur) — aucun
-- bypass caché, l'Admin est un Rôle comme les autres avec un listing explicite et complet.
insert into public.role_permission (role_id, permission_id)
select r.id, p.id
from (values
  ('player', 'renseigner_presence'),
  ('coach', 'gerer_rdv'),
  ('coach', 'gerer_selection_match'),
  ('coach', 'gerer_adhesions'),
  ('coach', 'voir_statistiques'),
  ('coach', 'creer_joueur'),
  ('coach', 'saisir_reponse_tiers'),
  ('admin', 'gerer_rdv'),
  ('admin', 'gerer_adhesions'),
  ('admin', 'voir_statistiques'),
  ('admin', 'creer_joueur'),
  ('admin', 'saisir_reponse_tiers'),
  ('admin', 'gerer_utilisateurs'),
  ('admin', 'declencher_scraper'),
  ('admin', 'anonymiser_saison')
) as grid(role_name, permission_name)
join public.role r on r.name = grid.role_name
join public.permission p on p.name = grid.permission_name;

-- ════════════════════════════════════════════════════════════════════════
-- 3. Lecture ouverte des tables de configuration RBAC
-- ════════════════════════════════════════════════════════════════════════
-- Non sensible (comparable à `team`/`competition`) : qui porte quel Rôle/Permission est déjà
-- public à tout authentifié aujourd'hui (`user.is_admin` était lisible via user_select_authenticated).
-- Pas de policy d'écriture : configuration figée, gérée manuellement (comme `team`/`competition`).

alter table public.role enable row level security;
create policy "role_select_authenticated" on public.role
  for select to authenticated
  using (true);

alter table public.permission enable row level security;
create policy "permission_select_authenticated" on public.permission
  for select to authenticated
  using (true);

alter table public.role_permission enable row level security;
create policy "role_permission_select_authenticated" on public.role_permission
  for select to authenticated
  using (true);

alter table public.user_role enable row level security;
create policy "user_role_select_authenticated" on public.user_role
  for select to authenticated
  using (true);

-- ════════════════════════════════════════════════════════════════════════
-- 4. membership.role_id — remplace membership.role (texte), backfill sans perte de droit
-- ════════════════════════════════════════════════════════════════════════

alter table public.membership add column role_id uuid references public.role (id);

update public.membership m
set role_id = r.id
from public.role r
where r.name = m.role;

alter table public.membership alter column role_id set not null;
alter table public.membership add constraint membership_user_team_role_unique unique (user_id, team_id, role_id);
alter table public.membership drop column role;

-- ════════════════════════════════════════════════════════════════════════
-- 5. user_role — backfill depuis user.is_admin (sans perte de droit)
-- ════════════════════════════════════════════════════════════════════════

insert into public.user_role (user_id, role_id)
select u.id, r.id
from public."user" u
join public.role r on r.name = 'admin'
where u.is_admin = true;

-- ════════════════════════════════════════════════════════════════════════
-- 6. has_permission() — fonction unique appelée par toutes les policies RLS (ADR-0001)
-- ════════════════════════════════════════════════════════════════════════
-- Deux voies d'octroi, jamais de bypass Admin caché :
--  - Rôle global (user_role, scope_type='club') : accordé quel que soit p_team_id.
--  - Rôle scopé Équipe (membership active, scope_type='equipe') : accordé pour p_team_id ; si
--    p_team_id est NULL, existentiel sur toutes les Équipes de l'Utilisateur (nécessaire pour les
--    vérifications hors contexte d'une Équipe précise, ex. create-user : "Entraîneur actif sur
--    n'importe quelle Équipe, ou Admin").
create function public.has_permission(p_user_id uuid, p_permission_name text, p_team_id uuid default null)
returns boolean
language sql
stable
security definer
set search_path = public
as $$
  select exists (
    select 1
    from public.user_role ur
    join public.role_permission rp on rp.role_id = ur.role_id
    join public.permission p on p.id = rp.permission_id
    where ur.user_id = p_user_id
      and p.name = p_permission_name
  )
  or exists (
    select 1
    from public.membership m
    join public.role_permission rp on rp.role_id = m.role_id
    join public.permission p on p.id = rp.permission_id
    where m.user_id = p_user_id
      and m.end_date is null
      and p.name = p_permission_name
      and (p_team_id is null or m.team_id = p_team_id)
  );
$$;

-- ════════════════════════════════════════════════════════════════════════
-- 7. Suppression de toutes les anciennes policies RLS is_admin()/has_active_membership(role) —
--    obligatoire avant de supprimer les fonctions dont elles dépendent (section 9) et avant de
--    recréer has_active_membership avec une nouvelle signature sans ambiguïté de surcharge
--    (section 8). Inventaire exhaustif, toutes tables confondues.
-- ════════════════════════════════════════════════════════════════════════

drop policy "user_insert_self" on public."user";
drop policy "user_update_self_or_admin" on public."user";
drop policy "team_select_member" on public.team;
drop policy "competition_select_member" on public.competition;
drop policy "recurring_slot_select_member" on public.recurring_slot;
drop policy "recurring_slot_write_coach" on public.recurring_slot;
drop policy "membership_select_member" on public.membership;
drop policy "membership_insert_coach" on public.membership;
drop policy "membership_update_coach" on public.membership;
drop policy "training_select_member" on public.training;
drop policy "training_insert_member_or_coach" on public.training;
drop policy "training_insert_coach_cancel" on public.training;
drop policy "training_update_coach" on public.training;
drop policy "training_delete_coach_manual" on public.training;
drop policy "match_select_member" on public.match;
drop policy "match_insert_coach" on public.match;
drop policy "match_update_coach" on public.match;
drop policy "match_delete_coach_manual" on public.match;
drop policy "training_cancellation_select_member" on public.training_cancellation;
drop policy "training_cancellation_insert_coach" on public.training_cancellation;
drop policy "training_cancellation_update_coach" on public.training_cancellation;
drop policy "training_cancellation_delete_coach" on public.training_cancellation;
drop policy "response_select_member" on public.response;
drop policy "response_insert_self_or_coach" on public.response;
drop policy "response_update_self_or_coach" on public.response;
drop policy "response_delete_self_or_coach" on public.response;
drop policy "match_selection_select_member" on public.match_selection;
drop policy "match_selection_insert_coach" on public.match_selection;
drop policy "match_selection_delete_coach_or_self" on public.match_selection;
drop policy "scraper_run_select_admin" on public.scraper_run;
drop policy "season_anonymization_select_admin" on public.season_anonymization;

drop function public.is_admin();
drop function public.has_active_membership(uuid, text);

-- ════════════════════════════════════════════════════════════════════════
-- 8. has_active_membership(uuid) — remplace l'ancienne surcharge (uuid, text) : plus de filtre
--    par Rôle texte, has_permission() s'en charge désormais. Ne reste qu'un test d'appartenance
--    active pure, pour les policies de lecture scope Adhésion (voir section 9).
-- ════════════════════════════════════════════════════════════════════════

create function public.has_active_membership(p_team_id uuid)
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
  );
$$;

-- ════════════════════════════════════════════════════════════════════════
-- 9. Recréation de toutes les policies RLS, via has_permission()/has_active_membership(uuid)
-- ════════════════════════════════════════════════════════════════════════

-- `user` — is_admin=false au insert n'a plus de sens (colonne supprimée en section 10) ; le bypass
-- d'édition d'un tiers devient gerer_utilisateurs (Bloquer/débloquer, corriger un nom d'affichage).
create policy "user_insert_self" on public."user"
  for insert to authenticated
  with check (id = auth.uid());

create policy "user_update_self_or_admin" on public."user"
  for update to authenticated
  using (id = auth.uid() or public.has_permission(auth.uid(), 'gerer_utilisateurs'))
  with check (id = auth.uid() or public.has_permission(auth.uid(), 'gerer_utilisateurs'));

-- `team`/`competition`/`recurring_slot` — lecture scope Adhésion active ; le bypass Admin (lecture
-- de toutes les Équipes sans y être Adhérent) passe par voir_statistiques, seule permission que
-- l'Admin comme l'Entraîneur détiennent et qui recouvre la visibilité complète d'une Équipe.
create policy "team_select_member" on public.team
  for select to authenticated
  using (public.has_active_membership(id) or public.has_permission(auth.uid(), 'voir_statistiques', id));

create policy "competition_select_member" on public.competition
  for select to authenticated
  using (public.has_active_membership(team_id) or public.has_permission(auth.uid(), 'voir_statistiques', team_id));

create policy "recurring_slot_select_member" on public.recurring_slot
  for select to authenticated
  using (public.has_active_membership(team_id) or public.has_permission(auth.uid(), 'voir_statistiques', team_id));

create policy "recurring_slot_write_coach" on public.recurring_slot
  for all to authenticated
  using (public.has_permission(auth.uid(), 'gerer_rdv', team_id))
  with check (public.has_permission(auth.uid(), 'gerer_rdv', team_id));

-- `membership`
create policy "membership_select_member" on public.membership
  for select to authenticated
  using (public.has_active_membership(team_id) or public.has_permission(auth.uid(), 'voir_statistiques', team_id));

create policy "membership_insert_coach" on public.membership
  for insert to authenticated
  with check (public.has_permission(auth.uid(), 'gerer_adhesions', team_id));

create policy "membership_update_coach" on public.membership
  for update to authenticated
  using (public.has_permission(auth.uid(), 'gerer_adhesions', team_id))
  with check (public.has_permission(auth.uid(), 'gerer_adhesions', team_id));

-- `training` — branche auto_slot (matérialisation à la première Réponse) : has_active_membership
-- resserré à 'player' par response_player_only.sql devient renseigner_presence (permission dédiée
-- Joueur). training_insert_coach_cancel (rétablissement par le Coach/Admin) → gerer_rdv.
create policy "training_select_member" on public.training
  for select to authenticated
  using (public.has_active_membership(team_id) or public.has_permission(auth.uid(), 'voir_statistiques', team_id));

create policy "training_insert_member_or_coach" on public.training
  for insert to authenticated
  with check (
    (source = 'manual' and public.has_permission(auth.uid(), 'gerer_rdv', team_id))
    or (source = 'auto_slot' and public.has_permission(auth.uid(), 'renseigner_presence', team_id))
  );

create policy "training_insert_coach_cancel" on public.training
  for insert to authenticated
  with check (
    source = 'auto_slot'
    and cancelled = true
    and public.has_permission(auth.uid(), 'gerer_rdv', team_id)
  );

create policy "training_update_coach" on public.training
  for update to authenticated
  using (public.has_permission(auth.uid(), 'gerer_rdv', team_id))
  with check (public.has_permission(auth.uid(), 'gerer_rdv', team_id));

create policy "training_delete_coach_manual" on public.training
  for delete to authenticated
  using (source = 'manual' and public.has_permission(auth.uid(), 'gerer_rdv', team_id));

-- `match`
create policy "match_select_member" on public.match
  for select to authenticated
  using (public.has_active_membership(team_id) or public.has_permission(auth.uid(), 'voir_statistiques', team_id));

create policy "match_insert_coach" on public.match
  for insert to authenticated
  with check (source = 'manual' and public.has_permission(auth.uid(), 'gerer_rdv', team_id));

create policy "match_update_coach" on public.match
  for update to authenticated
  using (public.has_permission(auth.uid(), 'gerer_rdv', team_id))
  with check (public.has_permission(auth.uid(), 'gerer_rdv', team_id));

create policy "match_delete_coach_manual" on public.match
  for delete to authenticated
  using (source = 'manual' and public.has_permission(auth.uid(), 'gerer_rdv', team_id));

-- `training_cancellation`
create policy "training_cancellation_select_member" on public.training_cancellation
  for select to authenticated
  using (public.has_active_membership(team_id) or public.has_permission(auth.uid(), 'voir_statistiques', team_id));

create policy "training_cancellation_insert_coach" on public.training_cancellation
  for insert to authenticated
  with check (created_by = auth.uid() and public.has_permission(auth.uid(), 'gerer_rdv', team_id));

create policy "training_cancellation_update_coach" on public.training_cancellation
  for update to authenticated
  using (public.has_permission(auth.uid(), 'gerer_rdv', team_id))
  with check (public.has_permission(auth.uid(), 'gerer_rdv', team_id));

create policy "training_cancellation_delete_coach" on public.training_cancellation
  for delete to authenticated
  using (public.has_permission(auth.uid(), 'gerer_rdv', team_id));

-- `response` — self (auto-déclaration) → renseigner_presence ; tiers (Coach/Admin, sans limite de
-- temps) → saisir_reponse_tiers. Reprend l'état final de response_self_finished_readonly.sql
-- (rdv_finished bloque uniquement l'auto-déclaration, jamais la saisie pour un tiers).
create policy "response_select_member" on public.response
  for select to authenticated
  using (
    public.has_active_membership(public.rdv_team_id(training_id, match_id))
    or public.has_permission(auth.uid(), 'voir_statistiques', public.rdv_team_id(training_id, match_id))
  );

create policy "response_insert_self_or_coach" on public.response
  for insert to authenticated
  with check (
    (
      user_id = auth.uid()
      and entered_by_user_id is null
      and public.has_permission(auth.uid(), 'renseigner_presence', public.rdv_team_id(training_id, match_id))
      and not public.rdv_finished(training_id, match_id)
    )
    or (
      user_id <> auth.uid()
      and entered_by_user_id = auth.uid()
      and public.has_permission(auth.uid(), 'saisir_reponse_tiers', public.rdv_team_id(training_id, match_id))
    )
  );

create policy "response_update_self_or_coach" on public.response
  for update to authenticated
  using (
    user_id = auth.uid()
    or public.has_permission(auth.uid(), 'saisir_reponse_tiers', public.rdv_team_id(training_id, match_id))
  )
  with check (
    (
      user_id = auth.uid()
      and entered_by_user_id is null
      and public.has_permission(auth.uid(), 'renseigner_presence', public.rdv_team_id(training_id, match_id))
      and not public.rdv_finished(training_id, match_id)
    )
    or (
      user_id <> auth.uid()
      and entered_by_user_id = auth.uid()
      and public.has_permission(auth.uid(), 'saisir_reponse_tiers', public.rdv_team_id(training_id, match_id))
    )
  );

create policy "response_delete_self_or_coach" on public.response
  for delete to authenticated
  using (
    (user_id = auth.uid() and not public.rdv_finished(training_id, match_id))
    or (
      user_id <> auth.uid()
      and public.has_permission(auth.uid(), 'saisir_reponse_tiers', public.rdv_team_id(training_id, match_id))
    )
  );

-- `match_selection` — écriture réservée à gerer_selection_match : contrairement aux autres
-- tables, l'Admin n'a PAS ce droit (résolution #145, décision explicite) — pas de bypass ici.
create policy "match_selection_select_member" on public.match_selection
  for select to authenticated
  using (
    public.has_active_membership(public.response_match_team_id(response_id))
    or public.has_permission(auth.uid(), 'voir_statistiques', public.response_match_team_id(response_id))
  );

create policy "match_selection_insert_coach" on public.match_selection
  for insert to authenticated
  with check (
    exists (select 1 from public.response r where r.id = match_selection.response_id and r.value = 'present')
    and public.has_permission(auth.uid(), 'gerer_selection_match', public.response_match_team_id(response_id))
  );

create policy "match_selection_delete_coach_or_self" on public.match_selection
  for delete to authenticated
  using (
    exists (select 1 from public.response r where r.id = match_selection.response_id and r.user_id = auth.uid())
    or public.has_permission(auth.uid(), 'gerer_selection_match', public.response_match_team_id(response_id))
  );

-- `scraper_run` / `season_anonymization` — lecture Admin devient les permissions dédiées.
create policy "scraper_run_select_admin" on public.scraper_run
  for select to authenticated
  using (public.has_permission(auth.uid(), 'declencher_scraper'));

create policy "season_anonymization_select_admin" on public.season_anonymization
  for select to authenticated
  using (public.has_permission(auth.uid(), 'anonymiser_saison'));

-- ════════════════════════════════════════════════════════════════════════
-- 10. Suppression de l'ancien modèle (bascule terminée)
-- ════════════════════════════════════════════════════════════════════════

drop trigger user_is_admin_guard on public."user";
drop function public.prevent_is_admin_change();
alter table public."user" drop column is_admin;

-- Remplace le flux Invitation par la création directe d'Utilisateur + gestion
-- des rôles, et introduit le Blocage (issue #75, résolution de #51).
-- Migration destructive assumée (voir résolution #51) : données de test
-- uniquement en base (club ~30 personnes), aucune migration de données réelle.

-- Plus de self-claim (spec §5.2 révolue) : l'attribution de Rôle passe
-- exclusivement par `membership_insert_coach`/`membership_update_coach`
-- (migration 20260825000000), déjà en place. À retirer avant `invitation`
-- (cette policy en dépend).
drop policy "membership_insert_self_claim" on public.membership;

-- `invitation` n'a plus lieu d'être : l'attribution de rôle devient
-- exclusivement Entraîneur/Admin (écriture directe sur `membership`).
-- DROP TABLE entraîne le DROP de ses policies et de son index — pas besoin
-- de les cibler individuellement.
drop table public.invitation;

-- Blocage (CONTEXT.md) : flag global posé/retiré uniquement par un Admin,
-- doublé côté Auth par `banned_until` sur `auth.users` (Edge Function
-- set-user-blocked, service_role). Lecture déjà couverte par
-- `user_select_authenticated` (using (true)) — aucune nouvelle policy nécessaire.
alter table public."user" add column blocked boolean not null default false;

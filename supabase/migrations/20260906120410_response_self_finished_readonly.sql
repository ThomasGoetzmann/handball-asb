-- Au-delà du bouton désactivé côté UI (issue #137), bloque ici la vraie porte d'entrée : un Joueur
-- ne doit pas pouvoir modifier sa propre Réponse (auto-déclaration, entered_by_user_id null) une
-- fois le Rdv « Terminé » (CONTEXT.md § Terminé), même en appelant l'API PostgREST directement.
-- La saisie/correction de la Réponse d'un tiers par un Coach/Admin (entered_by_user_id renseigné,
-- ou toute autre action sur un Rdv passé) reste sans limite de temps — voir issue #138.
--
-- `rdv_finished` : même seuil que RdvVisibility.IsPast côté C# (Entraînement : ends_at ; Match :
-- starts_at, qui n'a pas de fin). Un Match sans starts_at (pas encore fixé) n'a jamais de Réponse
-- possible (aucune Adhésion Joueur ne peut y répondre), donc jamais "Terminé" ici.
create function public.rdv_finished(p_training_id uuid, p_match_id uuid)
returns boolean
language sql
stable
security definer
set search_path = public
as $$
  select coalesce(
    (select ends_at <= now() from public.training where id = p_training_id),
    (select starts_at <= now() from public.match where id = p_match_id),
    false
  );
$$;

-- Comme response_player_only (migration précédente) : restreint un accès déjà ouvert, donc
-- drop/create plutôt qu'une policy additionnelle (les policies permissives se combinent en OR).
drop policy "response_insert_self_or_coach" on public.response;
create policy "response_insert_self_or_coach" on public.response
  for insert to authenticated
  with check (
    (
      user_id = auth.uid()
      and entered_by_user_id is null
      and public.has_active_membership(public.rdv_team_id(training_id, match_id), 'player')
      and not public.rdv_finished(training_id, match_id)
    )
    or (
      user_id <> auth.uid()
      and entered_by_user_id = auth.uid()
      and (public.is_admin() or public.has_active_membership(public.rdv_team_id(training_id, match_id), 'coach'))
    )
  );

drop policy "response_update_self_or_coach" on public.response;
create policy "response_update_self_or_coach" on public.response
  for update to authenticated
  using (
    user_id = auth.uid()
    or public.is_admin()
    or public.has_active_membership(public.rdv_team_id(training_id, match_id), 'coach')
  )
  with check (
    (
      user_id = auth.uid()
      and entered_by_user_id is null
      and public.has_active_membership(public.rdv_team_id(training_id, match_id), 'player')
      and not public.rdv_finished(training_id, match_id)
    )
    or (
      user_id <> auth.uid()
      and entered_by_user_id = auth.uid()
      and (public.is_admin() or public.has_active_membership(public.rdv_team_id(training_id, match_id), 'coach'))
    )
  );

-- `response_delete_self_or_coach` (annulation) : pas de entered_by_user_id à distinguer, donc la
-- règle self porte directement sur user_id = auth.uid() — un Coach/Admin qui annule la Réponse
-- d'un tiers (user_id <> auth.uid()) reste sans limite de temps.
drop policy "response_delete_self_or_coach" on public.response;
create policy "response_delete_self_or_coach" on public.response
  for delete to authenticated
  using (
    (user_id = auth.uid() and not public.rdv_finished(training_id, match_id))
    or (
      user_id <> auth.uid()
      and (public.is_admin() or public.has_active_membership(public.rdv_team_id(training_id, match_id), 'coach'))
    )
  );

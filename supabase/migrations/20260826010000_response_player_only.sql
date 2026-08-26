-- Clarification produit trouvée en testant l'écran Entraînement (issue #20) :
-- se marquer Présent/Absent soi-même est réservé au Rôle Joueur —
-- ni l'Entraîneur ni l'Admin (même cumulé avec une Adhésion sur l'Équipe) ne peuvent auto-déclarer leur propre présence.
-- Un Utilisateur joueur-entraîneur reste couvert : son Adhésion Joueur suffit.
--
-- Contrairement aux migrations précédentes (additives, spec §8), celle-ci RESTREINT un accès déjà ouvert :
-- impossible de le faire par une policy additionnelle,
-- les policies permissives d'une même commande se combinent en OR
-- (on ne peut qu'élargir, jamais réduire, en en ajoutant une) —
-- donc `drop`/`create` des policies existantes, seule option pour retirer un cas.
--
-- 1. `training_insert_member_or_coach` : la branche source=auto_slot
--    (matérialisation à la première Réponse, spec §4 étape 2) n'exigeait qu'une Adhésion active, tout rôle confondu.
drop policy "training_insert_member_or_coach" on public.training;
create policy "training_insert_member_or_coach" on public.training
  for insert to authenticated
  with check (
    (source = 'manual' and (public.is_admin() or public.has_active_membership(team_id, 'coach')))
    or (source = 'auto_slot' and public.has_active_membership(team_id, 'player'))
  );

-- 2. `response_insert_self_or_coach` / `response_update_self_or_coach` :
--    la branche self (auto-déclaration, entered_by_user_id null) n'exigeait aucune Adhésion du tout.
--    La saisie pour un tiers par l'Entraîneur/Admin (entered_by_user_id renseigné) est inchangée.
drop policy "response_insert_self_or_coach" on public.response;
create policy "response_insert_self_or_coach" on public.response
  for insert to authenticated
  with check (
    (
      user_id = auth.uid()
      and entered_by_user_id is null
      and public.has_active_membership(public.rdv_team_id(training_id, match_id), 'player')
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
    )
    or (
      user_id <> auth.uid()
      and entered_by_user_id = auth.uid()
      and (public.is_admin() or public.has_active_membership(public.rdv_team_id(training_id, match_id), 'coach'))
    )
  );

-- `response_delete_self_or_coach` (annulation, self ou Entraîneur/Admin) : pas touchée —
-- annuler sa propre Réponse reste possible même si le Rôle Joueur a été retiré depuis (historique).

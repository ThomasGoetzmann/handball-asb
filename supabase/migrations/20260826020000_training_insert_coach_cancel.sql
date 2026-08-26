-- Comble un trou RLS trouvé en implémentant l'Annulation d'Entraînement (issue #21).
-- CreateCancellationAsync doit matérialiser directement (déjà cancelled=true) toute occurrence
-- encore virtuelle dans une plage annulée, pour qu'elle reste visible (grisée, rétablissable par
-- l'Entraîneur/Admin) au lieu de purement et simplement disparaître de la liste.
--
-- Or `training_insert_member_or_coach` (resserrée par la migration 20260826010000,
-- response_player_only) n'autorise l'INSERT source=auto_slot qu'à un Joueur actif — cohérent avec
-- le seul déclencheur connu à l'époque (matérialisation à la première Réponse, spec §4 étape 2),
-- mais bloque l'Entraîneur/Admin qui n'a pas d'Adhésion Joueur sur l'Équipe.
--
-- Additive uniquement (spec §8) : nouvelle policy plutôt que modification de
-- `training_insert_member_or_coach`, les policies permissives d'une commande se combinent en OR.
-- Scope volontairement restreint à cancelled=true : ne rouvre pas la matérialisation "normale"
-- (non annulée) à l'Entraîneur/Admin, qui reste réservée au Joueur qui répond.
create policy "training_insert_coach_cancel" on public.training
  for insert to authenticated
  with check (
    source = 'auto_slot'
    and cancelled = true
    and (public.is_admin() or public.has_active_membership(team_id, 'coach'))
  );

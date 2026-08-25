-- Comble un trou RLS trouvé en implémentant le scaffold Blazor (issue #19).
-- La réclamation d'Invitation → Adhésion (spec §5.2) tourne côté client,
-- avec la session du destinataire (jamais service_role).
-- Or `membership_insert_coach` (migration #17) n'autorise que l'Entraîneur/Admin déjà membre
-- de l'Équipe à insérer une `membership` — pas l'invité, qui n'en a pas encore.
--
-- Même trou déjà comblé côté `invitation` par `invitation_update_coach_or_invitee_accept`
-- (migration #17) — resté ouvert côté `membership`.
--
-- Additive uniquement (spec §8) : nouvelle policy plutôt que modification de
-- `membership_insert_coach`, les policies permissives d'une commande se combinent en OR.
--
-- Piège vérifié empiriquement (à connaître si cette policy est retouchée) :
-- un client qui insère avec `Prefer: return=representation` (défaut du SDK C# `.Insert()`)
-- déclenche une réévaluation de la policy SELECT de `membership`, pour construire la ligne
-- retournée, mais cette ligne n'y est pas encore visible à cet instant.
-- Résultat : l'INSERT entier échoue, même si la policy INSERT est satisfaite.
-- Le correctif est côté appli (voir Auth/SessionClaimService.cs) :
-- demander `Returning = Minimal` sur cet INSERT précis.
create policy "membership_insert_self_claim" on public.membership
  for insert to authenticated
  with check (
    user_id = auth.uid()
    and exists (
      select 1 from public.invitation
      where invitation.team_id = membership.team_id
        and invitation.role = membership.role
        and invitation.email = (auth.jwt() ->> 'email')
        and invitation.status = 'pending'
    )
  );

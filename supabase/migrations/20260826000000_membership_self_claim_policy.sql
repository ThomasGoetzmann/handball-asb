-- Comble un trou RLS trouvé lors de l'implémentation du scaffold Blazor (issue #19) :
-- la réclamation d'Invitation → Adhésion (spec §5.2) tourne entièrement en code appli, avec la
-- session du destinataire lui-même (jamais service_role). Or la policy `membership_insert_coach`
-- (migration #17) n'autorise que l'Entraîneur/Admin déjà membre de l'Équipe à insérer une ligne
-- `membership` — pas l'invité, qui par définition n'a pas encore d'Adhésion sur cette Équipe.
--
-- Même trou que celui déjà comblé pour `invitation` par
-- `invitation_update_coach_or_invitee_accept` (migration #17, même commentaire "sans ça, la
-- réclamation... est impossible") — resté ouvert côté `membership`.
--
-- Additive uniquement (spec §8) : nouvelle policy plutôt que modification de
-- `membership_insert_coach` — les policies permissives d'une même commande se combinent en OR.
--
-- Piège vérifié empiriquement en implémentant #19, à connaître si cette policy est retouchée :
-- un client qui insère avec `Prefer: return=representation` (le défaut du SDK C# `.Insert()`)
-- déclenche, en plus de ce WITH CHECK, une réévaluation de la policy SELECT de `membership`
-- (`membership_select_member`, self-référentielle via `has_active_membership`) pour construire
-- la ligne retournée — et cette ligne qu'on vient d'insérer n'y est pas encore visible à cet
-- instant précis. Résultat : Postgres échoue l'INSERT entier ("new row violates row-level
-- security policy"), alors que cette policy-ci est satisfaite. Le correctif est côté appli
-- (voir Auth/SessionClaimService.cs) : demander `Returning = Minimal` sur cet INSERT précis.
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

-- Suppression réelle d'un Rdv manuel (issue #27, retour utilisateur post-livraison) : "Annuler"
-- (cancelled=true) reste le seul mécanisme pour un training/match auto-généré/scrapé — l'invariant
-- "jamais de suppression physique" (voir commentaires migration init) continue de s'appliquer à
-- eux. Un Rdv manuel (source=manual) est différent : c'est une saisie de l'Entraîneur/Admin,
-- corrigeable en la retirant complètement si elle n'aurait jamais dû exister (doublon, erreur de
-- saisie), sans laisser de ligne "Annulé" qui traîne dans la liste.

-- Les Réponses déjà données sur un Rdv manuel supprimé n'ont plus de sens à conserver isolément
-- (le Rdv lui-même disparaît) : cascade plutôt que de bloquer la suppression sur une contrainte FK.
alter table public.response drop constraint response_training_id_fkey;
alter table public.response add constraint response_training_id_fkey
  foreign key (training_id) references public.training (id) on delete cascade;

alter table public.response drop constraint response_match_id_fkey;
alter table public.response add constraint response_match_id_fkey
  foreign key (match_id) references public.match (id) on delete cascade;

create policy "training_delete_coach_manual" on public.training
  for delete to authenticated
  using (source = 'manual' and (public.is_admin() or public.has_active_membership(team_id, 'coach')));

create policy "match_delete_coach_manual" on public.match
  for delete to authenticated
  using (source = 'manual' and (public.is_admin() or public.has_active_membership(team_id, 'coach')));

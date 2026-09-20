-- Écran Calendrier (issue #190) : liste en lecture seule de tous les Matchs à
-- venir du Club, toutes Équipes/Compétitions confondues, accessible à tout
-- Utilisateur authentifié — y compris sans Adhésion (Bénévole pur).
--
-- Policies additives (permissives, donc combinées en OR avec
-- match_select_member/competition_select_member/team_select_member déjà en
-- place) : ces trois tables ne portent aucune donnée personnelle, seul un
-- calendrier de rencontres/structure du Club.
create policy "match_select_authenticated" on public.match
  for select to authenticated
  using (true);

create policy "competition_select_authenticated" on public.competition
  for select to authenticated
  using (true);

create policy "team_select_authenticated" on public.team
  for select to authenticated
  using (true);

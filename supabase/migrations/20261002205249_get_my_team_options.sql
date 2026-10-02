-- Options d'Équipe de l'Utilisateur courant en un seul appel : remplace les 3 RPC has_permission
-- par Équipe (renseigner_presence, gerer_rdv, voir_statistiques) que le client enchaînait en
-- série. Ajout seul : aucune table ni policy modifiée, l'ancien client continue de fonctionner.
-- SECURITY INVOKER (défaut) : la RLS de `team` reste appliquée comme avant.

create function public.get_my_team_options()
returns table (team_id uuid, team_name text, is_player boolean, is_coach_or_admin boolean, can_see_stats boolean)
language sql
stable
set search_path = public
as $$
  select o.id, o.name, o.is_player, o.is_coach_or_admin, o.can_see_stats
  from (
    select
      t.id,
      t.name,
      public.has_permission(auth.uid(), 'renseigner_presence', t.id) as is_player,
      public.has_permission(auth.uid(), 'gerer_rdv', t.id) as is_coach_or_admin,
      public.has_permission(auth.uid(), 'voir_statistiques', t.id) as can_see_stats
    from public.team t
  ) o
  where o.is_player or o.is_coach_or_admin or o.can_see_stats
  order by o.name collate "C";
$$;

grant execute on function public.get_my_team_options() to authenticated;

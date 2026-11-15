-- Alerte advisor 10 (docs/supabase-advisors.md) : clés étrangères sans index.
-- Sans index, supprimer un user, role ou permission parcourt toute la table référençante.
create index if not exists match_selection_selected_by_idx on public.match_selection (selected_by);
create index if not exists membership_role_id_idx on public.membership (role_id);
create index if not exists response_entered_by_user_id_idx on public.response (entered_by_user_id);
create index if not exists role_permission_permission_id_idx on public.role_permission (permission_id);
create index if not exists season_anonymization_performed_by_idx on public.season_anonymization (performed_by);
create index if not exists selection_notification_user_id_idx on public.selection_notification (user_id);
create index if not exists training_cancellation_created_by_idx on public.training_cancellation (created_by);
create index if not exists user_role_role_id_idx on public.user_role (role_id);

-- Aucune requête ne filtre sur season_start_date : l'app lit toute la table, la fonction d'Anonymisation n'y fait qu'insérer.
-- Ce n'est pas non plus une contrainte d'unicité, une Saison pouvant être anonymisée plusieurs fois.
drop index if exists public.season_anonymization_season_start_date_idx;

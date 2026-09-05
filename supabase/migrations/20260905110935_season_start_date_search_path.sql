-- Durcissement (linter Supabase, issue #117) : search_path mutable sur season_start_date,
-- même garde que is_admin()/has_active_membership()/rdv_team_id() (migration initiale).
alter function public.season_start_date(timestamptz) set search_path = public;

-- selection_notification n'a aucune policy, c'est voulu (advisor rls_enabled_no_policy).
-- Seuls l'Edge Function notify-selection (service_role) et anonymize_season_responses (security definer) y accèdent.
-- Les droits par défaut d'anon/authenticated sont révoqués : la RLS n'est plus la seule barrière.
comment on table public.selection_notification is
  'Réservée à service_role (Edge Function notify-selection) et aux fonctions security definer. Aucune policy RLS : jamais accessible à anon ni à authenticated.';

revoke all on table public.selection_notification from anon, authenticated;

-- Supprime la vue `unanswered_response` (migration initiale) : jamais utilisée par l'app, et créée
-- sans `security_invoker`, elle s'exécutait avec les droits de son propriétaire — la RLS de
-- `membership`/`training`/`match`/`response` ne s'y appliquait pas, et `anon` la lisait en entier
-- (droits Supabase par défaut). Garde-fou : supabase/tests/public_views_security_invoker_test.sql.
drop view if exists public.unanswered_response;

-- Correctif immédiat (issue #117) : `revoke all ... from public` (migration précédente) ne
-- suffit pas à empêcher anon/authenticated d'appeler anonymize_season_responses. Supabase
-- accorde EXECUTE à anon/authenticated/service_role directement (privilèges par défaut à la
-- création), indépendamment de PUBLIC — confirmé via pg_proc.proacl juste après la migration
-- précédente : anon et authenticated pouvaient exécuter la fonction malgré le revoke from public
-- déjà en place. Seul service_role (Edge Function season-anonymization) doit pouvoir l'appeler.
revoke execute on function public.anonymize_season_responses(date, uuid) from anon, authenticated;

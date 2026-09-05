-- Correctif (issue #117) : oubli dans la migration season_anonymization — response.user_id doit
-- pouvoir passer à NULL pour une Réponse anonymisée (voir anon_token), la contrainte NOT NULL
-- d'origine (migration initiale) ne l'a jamais été retirée. Repéré en testant réellement
-- anonymize_season_responses sur un stack local (`insert/update échouait avec
-- "null value in column user_id ... violates not-null constraint"`).
alter table public.response alter column user_id drop not null;

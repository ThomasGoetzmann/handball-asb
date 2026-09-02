-- Flag "déjà notifié" pour le rappel automatique aux non-répondants — Match (issue #103) :
-- indépendant par Match (pas partagé), même principe que training.notified (#102) — empêche de
-- renvoyer la notification à chaque passage hebdomadaire du job une fois le Match déjà notifié.
alter table public.match
  add column notified boolean not null default false;

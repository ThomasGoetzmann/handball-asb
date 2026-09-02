-- Flag "déjà notifié" pour le rappel automatique aux non-répondants (issue #102) : empêche
-- de renvoyer la notification à chaque passage du job avant que l'Entraînement ait lieu.
alter table public.training
  add column notified boolean not null default false;

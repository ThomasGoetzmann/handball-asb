-- `created_at` sur `training_cancellation` (issue #114) : l'id est un gen_random_uuid(), non
-- ordonnable dans le temps — nécessaire pour départager deux plages qui se chevauchent (rétablir
-- puis ré-annuler sur une période différente, l'ancienne ligne n'étant jamais supprimée) : le
-- motif affiché est celui de la ligne créée le plus récemment (résolution issue #94).
alter table public.training_cancellation
  add column created_at timestamptz not null default now();

-- Libellé facultatif d'un Entraînement (texte public affiché après la date et dans le titre
-- du rappel push). Les RLS insert/update existantes couvrent déjà la colonne.
alter table public.training
  add column label text check (label is null or (label = btrim(label) and char_length(label) between 1 and 60));

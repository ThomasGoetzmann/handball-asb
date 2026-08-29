-- Annulation d'un Match (issue #27, spec §3.2 : "créer/modifier/annuler un training/match").
-- Contrairement à l'Entraînement, un Match est toujours une ligne réelle (jamais d'occurrence
-- virtuelle à matérialiser) : annuler revient simplement à poser cancelled=true sur sa propre
-- ligne, sans plage ni table dédiée comme training_cancellation. Jamais supprimé physiquement
-- (même règle que training, §8 additive uniquement) : les Réponses déjà données restent
-- conservées.
alter table public.match add column cancelled boolean not null default false;

-- Aucune nouvelle policy nécessaire : `match_update_coach` autorise déjà l'Entraîneur/Admin à
-- modifier n'importe quelle colonne d'un Match, cancelled inclus.

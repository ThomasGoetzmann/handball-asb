-- Seed data : Équipes/Compétitions à seeder pour la saison 2026-2027 (issue
-- #156, liste actée sur #151).
--
-- Migration additive uniquement (spec §8) : ne jamais modifier ce fichier une
-- fois appliqué en prod, ajouter une nouvelle migration à la place.

-- `-11` — nouvelle Équipe, une seule Compétition FFHB bien que le club y
-- aligne 2 squads (M1/M2) dans 2 poules différentes de la même Compétition
-- (même ext_competitionId 32660, décidé sur #151 ; le flux iCal ramène déjà
-- les matchs des deux poules confondus, et le scraper HTML gère ce cas
-- depuis #157).
insert into public.team (name)
values ('-11');

insert into public.competition (team_id, label, ffhb_url)
select id, '-11', 'https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-11-11-ans-territoriale-masculins-32660/'
from public.team where name = '-11';

-- `-13` — nouvelle Équipe, une Compétition FFHB classique.
insert into public.team (name)
values ('-13');

insert into public.competition (team_id, label, ffhb_url)
select id, '-13', 'https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-10-13-ans-territoriale-masculins-32574/'
from public.team where name = '-13';

-- `BabyHand` / `École de Hand` — nouvelles Équipes jeunes sans calendrier
-- FFHB scrapable (fonctionnement en plateaux/regroupements, cf. #144/#148) :
-- chacune reçoit une Compétition manuelle (`ffhb_url` vide) qui portera ses
-- Tournois, saisis via le mécanisme générique de Rdv manuel (#27,
-- `CreateManualAsync`).
insert into public.team (name)
values ('BabyHand');

insert into public.competition (team_id, label, ffhb_url)
select id, 'BabyHand', null
from public.team where name = 'BabyHand';

insert into public.team (name)
values ('École de Hand');

insert into public.competition (team_id, label, ffhb_url)
select id, 'École de Hand', null
from public.team where name = 'École de Hand';

-- `SM` (existante) — nouvelle Compétition "Coupe d'encouragement Crédit
-- Mutuel Masc.", en plus de SM1/SM2 déjà seedées.
insert into public.competition (team_id, label, ffhb_url)
select id, 'CdM Enc.', 'https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-31-coupe-d-encouragement-credit-mutuel-masc-32834/'
from public.team where name = 'SM';

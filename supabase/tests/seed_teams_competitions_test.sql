-- Vérifie le seed des Équipes/Compétitions de la saison 2026-2027 (issue #156,
-- liste actée sur #151) : -11, -13, BabyHand, École de Hand créées, et nouvelle
-- Compétition "CdM Enc." ajoutée à l'Équipe SM existante.
begin;
select plan(7);

select set_eq(
  $$select name from public.team$$,
  $$values ('SM'), ('-11'), ('-13'), ('BabyHand'), ('École de Hand')$$,
  'Exactement 5 Équipes seedées : SM (existante) + -11, -13, BabyHand, École de Hand (nouvelles)'
);

select is(
  (select count(*)::int from public.team where name in ('-18', '-11 filles', '-17')),
  0,
  '-18, -11 filles et -17 ne sont pas seedées (hors scope, décidé sur #151)'
);

select results_eq(
  $$select c.label, c.ffhb_url from public.competition c join public.team t on t.id = c.team_id where t.name = '-11'$$,
  $$values ('-11', 'https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-11-11-ans-territoriale-masculins-32660/')$$,
  'Équipe -11 rattachée à une unique Compétition FFHB (même ext_competitionId que les 2 poules M1/M2)'
);

select results_eq(
  $$select c.label, c.ffhb_url from public.competition c join public.team t on t.id = c.team_id where t.name = '-13'$$,
  $$values ('-13', 'https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-10-13-ans-territoriale-masculins-32574/')$$,
  'Équipe -13 rattachée à sa Compétition FFHB classique'
);

select results_eq(
  $$select c.label, c.ffhb_url from public.competition c join public.team t on t.id = c.team_id where t.name = 'BabyHand'$$,
  $$values ('BabyHand', null::text)$$,
  'BabyHand a une unique Compétition manuelle (ffhb_url vide)'
);

select results_eq(
  $$select c.label, c.ffhb_url from public.competition c join public.team t on t.id = c.team_id where t.name = 'École de Hand'$$,
  $$values ('École de Hand', null::text)$$,
  'École de Hand a une unique Compétition manuelle (ffhb_url vide)'
);

select results_eq(
  $$select label, ffhb_url from public.competition c join public.team t on t.id = c.team_id where t.name = 'SM' order by label$$,
  $$values
    ('CdM Enc.', 'https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-31-coupe-d-encouragement-credit-mutuel-masc-32834/'),
    ('SM1', 'https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-02-2e-division-territoriale-masculins-32548/'),
    ('SM2', 'https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-04-4e-division-territoriale-masculins-32568/')
  $$,
  'Équipe SM existante engagée dans SM1, SM2 (déjà seedées) et la nouvelle CdM Enc.'
);

select * from finish();
rollback;

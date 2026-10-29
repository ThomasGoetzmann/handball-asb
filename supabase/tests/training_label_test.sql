-- Libellé d'un Entraînement : facultatif, 1 à 60 caractères, sans espace de bord.
begin;
select plan(5);

insert into public.team (id, name) values ('10000000-0000-0000-0000-0000000008aa', 'Equipe');

select lives_ok(
  $$insert into public.training (team_id, starts_at, ends_at, source, label)
    values ('10000000-0000-0000-0000-0000000008aa', '2026-11-03 19:00+00', '2026-11-03 21:00+00', 'manual', null)$$,
  'Pas de Libellé (NULL) est accepté'
);

select lives_ok(
  $$insert into public.training (team_id, starts_at, ends_at, source, label)
    values ('10000000-0000-0000-0000-0000000008aa', '2026-11-04 19:00+00', '2026-11-04 21:00+00', 'manual', repeat('a', 60))$$,
  'Un Libellé de 60 caractères est accepté'
);

select throws_ok(
  $$insert into public.training (team_id, starts_at, ends_at, source, label)
    values ('10000000-0000-0000-0000-0000000008aa', '2026-11-05 19:00+00', '2026-11-05 21:00+00', 'manual', repeat('a', 61))$$,
  '23514',
  null,
  'Un Libellé de 61 caractères est refusé'
);

select throws_ok(
  $$insert into public.training (team_id, starts_at, ends_at, source, label)
    values ('10000000-0000-0000-0000-0000000008aa', '2026-11-06 19:00+00', '2026-11-06 21:00+00', 'manual', '')$$,
  '23514',
  null,
  'Un Libellé vide est refusé (il doit être NULL)'
);

select throws_ok(
  $$insert into public.training (team_id, starts_at, ends_at, source, label)
    values ('10000000-0000-0000-0000-0000000008aa', '2026-11-07 19:00+00', '2026-11-07 21:00+00', 'manual', ' Match ')$$,
  '23514',
  null,
  'Un Libellé avec espaces de bord est refusé'
);

select * from finish();
rollback;

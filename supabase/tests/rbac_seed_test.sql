-- Vérifie le seed RBAC (issue #155) : 5 Rôles, 10 Permissions, grille role_permission exacte
-- (résolution #145) — aucun Rôle/Permission en trop ou manquant, aucune ligne de grille erronée.
begin;
select plan(8);

select results_eq(
  $$select name, scope_type from public.role order by name$$,
  $$values
    ('admin', 'club'),
    ('coach', 'equipe'),
    ('manager', 'club'),
    ('player', 'equipe'),
    ('volunteer', 'club')
  $$,
  'Les 5 Rôles sont seedés avec le bon scope_type'
);

select results_eq(
  $$select name from public.permission order by name$$,
  $$values
    ('anonymiser_saison'),
    ('creer_joueur'),
    ('declencher_scraper'),
    ('gerer_adhesions'),
    ('gerer_rdv'),
    ('gerer_selection_match'),
    ('gerer_utilisateurs'),
    ('renseigner_presence'),
    ('saisir_reponse_tiers'),
    ('voir_statistiques')
  $$,
  'Les 10 Permissions nommées dans #145 sont seedées'
);

select is(
  (select count(*)::int from public.permission),
  10,
  'Exactement 10 Permissions (pas de doublon ni d''oubli)'
);

select results_eq(
  $$select p.name from public.role_permission rp
    join public.role r on r.id = rp.role_id
    join public.permission p on p.id = rp.permission_id
    where r.name = 'player' order by p.name$$,
  $$values ('renseigner_presence')$$,
  'Joueur : uniquement renseigner_presence'
);

select results_eq(
  $$select p.name from public.role_permission rp
    join public.role r on r.id = rp.role_id
    join public.permission p on p.id = rp.permission_id
    where r.name = 'coach' order by p.name$$,
  $$values
    ('creer_joueur'),
    ('gerer_adhesions'),
    ('gerer_rdv'),
    ('gerer_selection_match'),
    ('saisir_reponse_tiers'),
    ('voir_statistiques')
  $$,
  'Entraîneur : exactement les 6 permissions de la résolution #145'
);

select results_eq(
  $$select p.name from public.role_permission rp
    join public.role r on r.id = rp.role_id
    join public.permission p on p.id = rp.permission_id
    where r.name = 'admin' order by p.name$$,
  $$values
    ('anonymiser_saison'),
    ('creer_joueur'),
    ('declencher_scraper'),
    ('gerer_adhesions'),
    ('gerer_rdv'),
    ('gerer_utilisateurs'),
    ('saisir_reponse_tiers'),
    ('voir_statistiques')
  $$,
  'Admin : 8 permissions, sans gerer_selection_match ni renseigner_presence (résolution #145)'
);

select is(
  (select count(*)::int from public.role_permission rp join public.role r on r.id = rp.role_id where r.name = 'volunteer'),
  0,
  'Bénévole : aucune permission pour l''instant (résolution #145)'
);

select results_eq(
  $$select p.name from public.role_permission rp
    join public.role r on r.id = rp.role_id
    join public.permission p on p.id = rp.permission_id
    where r.name = 'manager' order by p.name$$,
  $$values ('voir_statistiques')$$,
  'Responsable : voir_statistiques uniquement (issue #159, voit toutes les Équipes comme l''Admin)'
);

select * from finish();
rollback;

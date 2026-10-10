# RBAC : rôles et permissions configurables en base

## Contexte

Le modèle initial était figé en code : `membership.role` (texte `player`/`coach`) et `user.is_admin` (flag global), sans notion de Bénévole ni de permission granulaire. La carte [Itération v3](https://github.com/ThomasGoetzmann/handball-asb/issues/142) a besoin d'un modèle configurable en base pour supporter cinq Rôles (Joueur, Entraîneur, Bénévole, Responsable, Admin) et pour que de futures permissions s'ajoutent sans déploiement.

## Décision

Trois tables : `role` (avec `scope_type` : `equipe` pour Joueur/Entraîneur, `club` pour Bénévole/Responsable/Admin), `permission` (nom, catégorie, description), `role_permission` (jointure). Joueur/Entraîneur restent portés par `membership` (`role_id` remplace le texte) ; Bénévole/Responsable/Admin sont assignés via une nouvelle table `user_role` (pas d'Adhésion), qui remplace `user.is_admin`. Une seule fonction `SECURITY DEFINER stable` `has_permission(user_id, permission_name, team_id default null)` porte toutes les décisions d'écriture et d'accès étendu des policies RLS — aucun bypass Admin. La lecture du contenu d'une Équipe reste ouverte à ses Adhérents (`has_active_membership(team_id)`), indépendamment de toute Permission. Les permissions sont strictement dérivées du Rôle (pas d'assignation individuelle en v1).

Conception initiale (10 permissions, plan de migration) : résolution de l'issue [#145](https://github.com/ThomasGoetzmann/handball-asb/issues/145).

### Grille Rôle → Permission

État courant, après les amendements de [#159](https://github.com/ThomasGoetzmann/handball-asb/issues/159) (le Responsable voit les statistiques) et [#174](https://github.com/ThomasGoetzmann/handball-asb/issues/174)/[#179](https://github.com/ThomasGoetzmann/handball-asb/issues/179) (`creer_joueur` renommée `creer_utilisateur`, nouvelle `gerer_roles_globaux` ; l'Entraîneur perd la gestion des Membres au profit du Responsable) :

| Permission | Catégorie | Joueur | Entraîneur | Bénévole | Responsable | Admin |
|---|---|:-:|:-:|:-:|:-:|:-:|
| `renseigner_presence` | Équipe | ✓ | | | | |
| `gerer_rdv` | Équipe | | ✓ | | | ✓ |
| `gerer_selection_match` | Équipe | | ✓ | | | |
| `voir_statistiques` | Équipe | | ✓ | | ✓ | ✓ |
| `gerer_adhesions` | Équipe | | | | ✓ | ✓ |
| `saisir_reponse_tiers` | Utilisateur | | ✓ | | | ✓ |
| `creer_utilisateur` | Utilisateur | | | | ✓ | ✓ |
| `gerer_utilisateurs` | Utilisateur | | | | ✓ | ✓ |
| `gerer_roles_globaux` | Utilisateur | | | | ✓ | ✓ |
| `declencher_scraper` | Administration | | | | | ✓ |
| `anonymiser_saison` | Administration | | | | | ✓ |

Bénévole ne porte encore aucune Permission (futures permissions « Organisation », modèle des postes bénévoles). `gerer_roles_globaux` ne permet jamais d'attribuer le Rôle Admin, qui reste hors UI (garde-fou `prevent_admin_role_change`, voir [runbook premier Admin](../runbooks/premier-admin.md)).

## Options écartées

- **Claims JWT custom** pour porter les permissions : quasi gratuit à lire, mais figé jusqu'au refresh de token (~1h) — latence de révocation jugée inacceptable (blocage d'un Utilisateur, retrait d'une permission).
- **Bypass `is_admin() OR ...`** dans les policies (le pattern initial) : rejeté au profit d'un vrai listing explicite des permissions d'Admin dans `role_permission`, pour que le modèle reste entièrement piloté par les données, sans exception cachée dans le code SQL.
- **Permissions assignables individuellement** à un Utilisateur en plus de son Rôle : écarté pour la v1 (complexité non justifiée tant qu'aucun besoin concret ne l'exige).
- **Hiérarchie de rôles** (`role.parent_role_id`) pour exprimer que Responsable est un sur-ensemble de Bénévole : écarté au profit d'une duplication à plat des lignes `role_permission` — un seul cas de sur-ensemble sur 5 Rôles ne justifie pas le schéma générique.

## Conséquences

La migration (`membership.role_id`, `user_role`, réécriture des policies RLS, suppression de `user.is_admin`) a été livrée par l'issue #155, avec non-régression validée par une suite TDD (`supabase/tests/rbac_*.sql`, `supabase/tests/has_permission_test.sql`) comparant les décisions d'accès de l'ancien et du nouveau modèle pour chaque persona — à deux exceptions explicitement actées (résolution #145) : l'Admin ne détient pas `gerer_selection_match` ni `renseigner_presence`.

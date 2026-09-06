# RBAC : rôles et permissions configurables en base

Status: accepted (conception actée — migration pas encore implémentée)

## Contexte

Le modèle actuel est figé en code : `membership.role` (texte `player`/`coach`) et `user.is_admin` (flag global), sans notion de Bénévole ni de permission granulaire. La carte [Itération v3](https://github.com/ThomasGoetzmann/handball-asb/issues/142) a besoin d'un modèle configurable en base pour supporter cinq Rôles (Joueur, Entraîneur, Bénévole, Responsable, Admin) et pour que de futures permissions s'ajoutent sans déploiement.

## Décision

Trois tables : `role` (avec `scope_type` : `equipe` pour Joueur/Entraîneur, `club` pour Bénévole/Responsable/Admin), `permission` (nom, catégorie, description), `role_permission` (jointure). Joueur/Entraîneur restent portés par `membership` (`role_id` remplace le texte) ; Bénévole/Responsable/Admin sont assignés via une nouvelle table `user_role` (pas d'Adhésion), qui remplace `user.is_admin`. Une seule fonction `SECURITY DEFINER stable` `has_permission(user_id, permission_name, team_id default null)` est appelée uniformément par toutes les policies RLS — aucun bypass Admin. Les permissions sont strictement dérivées du Rôle (pas d'assignation individuelle en v1).

Détail complet des 10 permissions, de la grille rôle→permission et du plan de migration : résolution de l'issue [#145](https://github.com/ThomasGoetzmann/handball-asb/issues/145).

## Options écartées

- **Claims JWT custom** pour porter les permissions : quasi gratuit à lire, mais figé jusqu'au refresh de token (~1h) — latence de révocation jugée inacceptable (blocage d'un Utilisateur, retrait d'une permission).
- **Bypass `is_admin() OR ...`** dans les policies (le pattern actuel) : rejeté au profit d'un vrai listing explicite des permissions d'Admin dans `role_permission`, pour que le modèle reste entièrement piloté par les données, sans exception cachée dans le code SQL.
- **Permissions assignables individuellement** à un Utilisateur en plus de son Rôle : écarté pour la v1 (complexité non justifiée tant qu'aucun besoin concret ne l'exige).
- **Hiérarchie de rôles** (`role.parent_role_id`) pour exprimer que Responsable est un sur-ensemble de Bénévole : écarté au profit d'une duplication à plat des lignes `role_permission` — un seul cas de sur-ensemble sur 5 Rôles ne justifie pas le schéma générique.

## Conséquences

La migration (`membership.role_id`, `user_role`, réécriture des policies RLS, suppression de `user.is_admin`) reste à implémenter, avec une exigence stricte de non-régression validée par TDD (chaque Utilisateur doit conserver exactement les mêmes droits effectifs après migration). `CONTEXT.md` sera amendé avec le vocabulaire final (Rôle, Permission, Responsable, etc.) au moment où cette migration sera effectivement livrée — pas avant, pour rester cohérent avec le reste du glossaire qui documente le modèle implémenté, jamais un modèle cible.

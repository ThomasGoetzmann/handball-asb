# Alertes Supabase (advisors)

Relevé du projet de production `handball-asb` au 2026-11-15 : 0 erreur, 58 warnings, 10 infos.
Pour le régénérer :

```bash
supabase db advisors --remote --type all --level info --fail-on none
```

Les points sont classés par ordre de priorité de correction.

## 1. `get_user_by_email` appelable par tous ✅ corrigé

N'importe qui, même non connecté, pouvait savoir si un email a un compte.
Corrigé par la migration `20261115000000_get_user_by_email_revoke.sql` (commit `58955eb`) : seul `service_role` peut l'appeler, `search_path` figé.

## 2. `rls_auto_enable()` exposée via l'API ✅ corrigé

| Niveau | Alerte |
|---|---|
| WARN | `anon_security_definer_function_executable` |
| WARN | `authenticated_security_definer_function_executable` |

Fonction utilitaire d'event trigger, sans raison d'être appelable via `/rest/v1/rpc/`.
Corrigé par la migration `20261116000000_advisors_function_grants.sql` : `execute` révoqué à `public`, `anon` et `authenticated`.
La fonction est créée par la plateforme et absente de la stack locale : la migration la traite seulement si elle existe.

## 3. Fonctions d'aide RLS appelables par `anon` ✅ corrigé

| Niveau | Alerte | Fonctions |
|---|---|---|
| WARN | `anon_security_definer_function_executable` (5) | `has_active_membership`, `has_permission`, `rdv_finished`, `rdv_team_id`, `response_match_team_id` |
| WARN | `authenticated_security_definer_function_executable` (5) | les mêmes |

Corrigé par la migration `20261116000000_advisors_function_grants.sql` : `execute` révoqué à `public` et `anon`, accordé explicitement à `authenticated`.
Aucune politique visant `anon` ne les appelle.
Garder `authenticated` : les politiques RLS appellent ces fonctions, les révoquer casserait l'app.
Les 5 warnings `authenticated` sont donc acceptés.

## 4. `search_path` non figé ✅ corrigé

| Niveau | Alerte | Fonctions |
|---|---|---|
| WARN | `function_search_path_mutable` (2) | `prevent_admin_role_change`, `stamp_responded_at` |

Corrigé par la migration `20261116000000_advisors_function_grants.sql` : `search_path = ''`.
Les corps étaient déjà qualifiés (`public.role`, `auth.role()`, `now()` est dans `pg_catalog`), ils sont inchangés.

## 5. Protection contre les mots de passe compromis désactivée

| Niveau | Alerte |
|---|---|
| WARN | `auth_leaked_password_protection` |

Réglage du dashboard (Auth), vérification via HaveIBeenPwned.
Peut ne pas être disponible sur le plan gratuit.

## 6. Expiration des OTP email > 1 h

| Niveau | Alerte |
|---|---|
| WARN | `auth_otp_long_expiry` |

Réglage du dashboard (Auth) : passer à 3600 s ou moins.

## 7. `selection_notification` : RLS sans politique ✅ corrigé

| Niveau | Alerte |
|---|---|
| INFO | `rls_enabled_no_policy` |

Voulu : seuls l'Edge Function `notify-selection` (`service_role`) et `anonymize_season_responses` (security definer) y accèdent, jamais l'app.
Rendu explicite par la migration `20261116000100_selection_notification_revoke.sql` : `comment on table`, et droits révoqués pour `anon` et `authenticated`.
Pas de politique de refus : sans droits sur la table, elle serait du code mort.
L'info `rls_enabled_no_policy` reste donc affichée, et est acceptée.

## 8. Politiques permissives multiples ✅ corrigé

| Niveau | Table | Action | Politiques |
|---|---|---|---|
| WARN | `competition` | SELECT | `competition_select_authenticated`, `competition_select_member` |
| WARN | `match` | SELECT | `match_select_authenticated`, `match_select_member` |
| WARN | `team` | SELECT | `team_select_authenticated`, `team_select_member` |
| WARN | `recurring_slot` | SELECT | `recurring_slot_select_member`, `recurring_slot_write_coach` |
| WARN | `training` | INSERT | `training_insert_coach_cancel`, `training_insert_member_or_coach` |

Corrigé par la migration `20261116000200_advisors_rls_policies.sql`, avec le point 9 : une politique par table et par action, condition = OR des deux.
- `competition`, `match`, `team` : `*_select_member` supprimée, `*_select_authenticated` (`true`) suffit.
- `recurring_slot` : `recurring_slot_write_coach` (`for all`) éclatée en `recurring_slot_insert_coach`, `_update_coach`, `_delete_coach` ; sa partie lecture rejoint `recurring_slot_select_member`.
- `training` : `training_insert_coach_cancel` devient une branche de `training_insert_member_or_coach`.

Couvert par `supabase/tests/rls_merged_policies_test.sql`, en plus de `rbac_rls_non_regression_test.sql`.

## 9. `auth.<fonction>()` réévalué à chaque ligne ✅ corrigé

37 warnings `auth_rls_initplan` : remplacer `auth.uid()` par `(select auth.uid())` dans les politiques.
Changement mécanique, sans effet visible à l'échelle d'un club.

Corrigé par la migration `20261116000200_advisors_rls_policies.sql`, logique inchangée.
`competition_select_member`, `match_select_member`, `team_select_member` et `recurring_slot_write_coach` n'existent plus (point 8) ; les nouvelles politiques de `recurring_slot` utilisent aussi `(select auth.uid())`.
Plus aucun warning `auth_rls_initplan` en local.

| Table | Politiques |
|---|---|
| `competition` | `competition_select_member` |
| `match` | `match_select_member`, `match_insert_coach`, `match_update_coach`, `match_delete_coach_manual` |
| `match_selection` | `match_selection_select_member`, `match_selection_insert_coach`, `match_selection_delete_coach_or_self` |
| `membership` | `membership_select_member`, `membership_insert_coach`, `membership_update_coach` |
| `push_subscriptions` | `push_subscriptions_select_self`, `push_subscriptions_insert_self`, `push_subscriptions_update_self`, `push_subscriptions_delete_self` |
| `recurring_slot` | `recurring_slot_select_member`, `recurring_slot_write_coach` |
| `response` | `response_select_member`, `response_insert_self_or_coach`, `response_update_self_or_coach`, `response_delete_self_or_coach` |
| `scraper_run` | `scraper_run_select_admin` |
| `season_anonymization` | `season_anonymization_select_admin` |
| `team` | `team_select_member` |
| `training` | `training_select_member`, `training_insert_member_or_coach`, `training_insert_coach_cancel`, `training_update_coach`, `training_delete_coach_manual` |
| `training_cancellation` | `training_cancellation_select_member`, `training_cancellation_insert_coach`, `training_cancellation_update_coach`, `training_cancellation_delete_coach` |
| `user` | `user_insert_self`, `user_update_self_or_admin` |
| `user_role` | `user_role_insert_manager`, `user_role_delete_manager` |

## 10. Index ✅ corrigé

Négligeable à cette taille de données.

| Niveau | Alerte | Détail |
|---|---|---|
| INFO | `unindexed_foreign_keys` | `match_selection.match_selection_selected_by_fkey` |
| INFO | `unindexed_foreign_keys` | `membership.membership_role_id_fkey` |
| INFO | `unindexed_foreign_keys` | `response.response_entered_by_user_id_fkey` |
| INFO | `unindexed_foreign_keys` | `role_permission.role_permission_permission_id_fkey` |
| INFO | `unindexed_foreign_keys` | `season_anonymization.season_anonymization_performed_by_fkey` |
| INFO | `unindexed_foreign_keys` | `selection_notification.selection_notification_user_id_fkey` |
| INFO | `unindexed_foreign_keys` | `training_cancellation.training_cancellation_created_by_fkey` |
| INFO | `unindexed_foreign_keys` | `user_role.user_role_role_id_fkey` |
| INFO | `unused_index` | `season_anonymization_season_start_date_idx` |

Corrigé par la migration `20261116000300_advisors_indexes.sql`.
Un index par clé étrangère, sur sa colonne : aucune des 8 n'avait d'index qui commence par elle.
`membership.role_id`, `role_permission.permission_id` et `user_role.role_id` sont dans un index composite, mais pas en première colonne : il ne sert pas à les chercher seules.
`season_anonymization_season_start_date_idx` est supprimé : aucune requête ne filtre sur cette colonne, et ce n'est pas une contrainte d'unicité.

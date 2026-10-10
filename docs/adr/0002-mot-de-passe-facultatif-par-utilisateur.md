# Mot de passe facultatif par Utilisateur, vérifié côté serveur

Status: accepted (à implémenter)

## Contexte

La Connexion se fait par email seul (Edge Function `generate-login-link`, compromis v1 assumé, voir #34). Quiconque connaît l'email d'un Admin obtient donc ses droits. Le compte Admin principal doit être protégé, sans envoyer d'email (pas de SMTP, décision #19) et sans que son adresse apparaisse dans l'application.

## Décision

- Mot de passe **facultatif, par Utilisateur** (opt-in) : stocké nativement par GoTrue (`auth.users.encrypted_password`, bcrypt), posé à la main hors de l'app, avec un **marqueur explicite** `raw_app_meta_data.password_required = true` (écrit uniquement côté serveur, contrairement à `raw_user_meta_data`). Un Utilisateur qui porte ce marqueur ne peut plus se connecter par email seul (refus côté serveur, pas seulement dans le formulaire). Le marqueur est indispensable : sur Supabase hébergé, GoTrue pose un hash aléatoire sur **tous** les comptes créés sans mot de passe (`create-user`), donc la simple présence d'un hash ne distingue rien (constaté en prod : 40 comptes sur 40).
- Pas de lien avec le Rôle Admin : aucune logique de connexion ne dépend de `user_role`.
- Vérification **dans une nouvelle Edge Function `login`** (paramètre `password` optionnel), à côté de `generate-login-link`, d'abord conservée pour les anciennes versions de l'application (le client est une SPA/PWA : des versions plus anciennes peuvent rester en cache), puis retirée du repo : lecture du marqueur via une fonction SQL `SECURITY DEFINER` `user_requires_password` réservée à `service_role`, vérification via GoTrue côté serveur, puis génération du `hashed_token` habituel (le client réutilise `SignInWithTokenHashAsync`).
- Alias de saisie (`admin`, `entr`) résolus côté serveur par le secret `LOGIN_ALIASES` (JSON `{"alias": "email"}`, `ADMIN_LOGIN_EMAIL` restant lu en repli pour `admin`) : l'email ne transite jamais par le navigateur. Un alias exige un mot de passe.

## Alternatives écartées

- `signInWithPassword` depuis le client : impose de connaître l'email côté navigateur.
- Mot de passe obligatoire pour tout Admin : risque de verrouillage, pas de bénéfice supplémentaire pour la v1.
- Table de hash maison : plus de code, aucun avantage face au natif GoTrue.

## Conséquences

- **Tant que `generate-login-link` est déployée en prod, le mot de passe ne protège rien** : elle ignore le mot de passe et connecte par email seul n'importe quel compte, y compris protégé. Son code est retiré du repo, mais la protection n'est effective qu'après `supabase functions delete generate-login-link`, à faire une fois l'application à jour partout. Un premier déploiement qui remplaçait `generate-login-link` a cassé les anciens clients, d'où ce découpage.
- Pas de verrouillage de compte : on s'appuie sur les limites de débit par IP de GoTrue (acceptable pour ~30 personnes).
- `password_required` révèle qu'un compte a un mot de passe (fuite négligeable, `unknown_email` révèle déjà l'existence d'un compte).
- Les tests Playwright qui se connectent en `admin@yopmail.com` par email seul ne passeront plus (déjà instables, voir mémoire du projet) : aucun second compte Admin sans mot de passe n'est créé en prod pour les contourner.
- Le secret `LOGIN_ALIASES`, la migration et le redéploiement sont des actions prod à confirmer une à une.

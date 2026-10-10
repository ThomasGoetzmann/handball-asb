# Provisionner le premier compte Admin

Contexte : la création d'un Utilisateur dans l'app (parcours Inscrire, Edge Function `create-user`)
exige la Permission `creer_utilisateur`, détenue seulement par un Admin ou un Responsable. Ce
runbook couvre le cas où **aucun Admin n'existe encore** : il faut créer ce tout premier compte à
la main.

Cette même procédure sert aussi de **filet de secours** en cas de perte d'accès Admin, et reste la
**seule façon d'accorder le Rôle Admin** (table `user_role`, issue #155/RBAC) à qui que ce soit —
même après le lancement. Aucun écran de l'app ne permet d'assigner ce Rôle (garde-fou
`prevent_admin_role_change`) : c'est une décision volontairement manuelle.

Le compte Admin est protégé par un **mot de passe** (voir
[ADR 0002](../adr/0002-mot-de-passe-facultatif-par-utilisateur.md)) : sans lui, quiconque connaît
son email obtiendrait ses droits, la Connexion se faisant sinon par email seul.

Prérequis : accès au dashboard Supabase du projet (rôle Owner/Admin sur le projet).

## Étape 1 — Créer l'utilisateur Auth avec son mot de passe

1. Dashboard Supabase → **Authentication → Users → Add user → Create new user**.
2. Renseigner l'email de la personne qui sera Admin, et son **mot de passe**.
3. Cocher **Auto Confirm User** (l'app n'envoie jamais d'email d'authentification — voir la
   résolution de [#19](https://github.com/ThomasGoetzmann/handball-asb/issues/19)).
4. Valider, puis noter l'`id` (UUID) généré (colonne `UID` dans la liste des utilisateurs).

## Étape 2 — Créer la ligne `public.user`, le Rôle Admin et le marqueur de mot de passe

Dans le **SQL Editor** du dashboard Supabase (`user` est un mot réservé Postgres, d'où les guillemets doubles) :

```sql
insert into public."user" (id, display_name)
values ('<uuid-étape-1>', '<prénom ou surnom choisi>');

insert into public.user_role (user_id, role_id)
select '<uuid-étape-1>', id from public.role where name = 'admin';

update auth.users
set raw_app_meta_data = raw_app_meta_data || '{"password_required": true}'
where id = '<uuid-étape-1>';
```

`display_name` est soumis à une contrainte d'unicité — choisir un nom qui n'est pas déjà pris.

Le marqueur `password_required` est ce qui fait refuser la connexion par email seul : sans lui, le
mot de passe ne protège rien (GoTrue pose un hash sur tous les comptes, voir ADR 0002). À
l'inverse, ne jamais poser le marqueur sur un compte dont personne ne connaît le mot de passe : il
ne pourrait plus se connecter.

## Étape 3 — (Facultatif) Alias de connexion

Pour se connecter en saisissant un pseudo (ex. `admin`) au lieu de l'email, ajouter l'alias au
secret `LOGIN_ALIASES` des Edge Functions (JSON `{"alias": "email"}`, à fusionner avec les alias
existants) :

```bash
supabase secrets set LOGIN_ALIASES='{"admin": "<email-utilisé-étape-1>", "entr": "<email-existant>"}'
```

Action prod : la confirmer explicitement avant de la lancer. Un alias exige toujours un mot de
passe.

## Étape 4 — Se connecter

Ouvrir l'app, saisir l'email (ou l'alias) puis le mot de passe. La Connexion passe par l'Edge
Function `login`, qui vérifie le mot de passe côté serveur.

## Cas d'un admin supplémentaire ou d'une récupération d'accès

Même procédure, en sautant les étapes déjà faites :

- Si le compte Auth existe déjà sans mot de passe connu (ou pour le changer) : le poser en SQL —
  le « Reset password » du dashboard passe par un email, que l'app n'envoie jamais :

  ```sql
  update auth.users
  set encrypted_password = extensions.crypt('<mot-de-passe>', extensions.gen_salt('bf'))
  where id = '<uuid>';
  ```

- Si la ligne `public.user` existe déjà mais sans le Rôle Admin : ne garder de l'Étape 2 que
  l'insertion dans `user_role` et la pose du marqueur.

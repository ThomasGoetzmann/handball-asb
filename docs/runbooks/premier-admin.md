# Provisionner le premier compte Admin

Contexte : le flux d'Invitation (voir [CONTEXT.md](../../CONTEXT.md), entrée Invitation) suppose qu'un
Entraîneur ou un Admin existe déjà pour inviter quelqu'un — la policy RLS sur la table `invitation`
l'exige. Ce runbook couvre le cas où **aucun Admin n'existe encore** : il faut créer ce tout premier
compte à la main.

Cette même procédure sert aussi de **filet de secours** en cas de perte d'accès Admin, et reste la
**seule façon d'accorder le Rôle Admin** (table `user_role`, issue #155/RBAC — remplace l'ex-colonne
`user.is_admin`) à qui que ce soit — même après le lancement. Aucun écran de l'app ne permet
d'assigner ce Rôle : c'est une décision volontairement manuelle.

Prérequis : accès au dashboard Supabase du projet (rôle Owner/Admin sur le projet), et la clé
`service_role` (*Project Settings → API*).

## Étape 1 — Créer l'utilisateur Auth

1. Dashboard Supabase → **Authentication → Users → Add user**.
2. Renseigner l'email de la personne qui sera Admin.
3. Cocher **Auto Confirm User** (l'app n'a pas de SMTP configuré — voir la résolution de
   [Concevoir le flux technique des Invitations](https://github.com/ThomasGoetzmann/handball-asb/issues/8) —
   on ne veut pas dépendre de l'envoi d'email natif de Supabase).
4. Ne pas définir de mot de passe (laisser vide) — l'app n'utilise jamais de mot de passe.
5. Valider, puis noter l'`id` (UUID) généré (colonne `UID` dans la liste des utilisateurs).

## Étape 2 — Créer la ligne `public.user` et le Rôle Admin

Dans le **SQL Editor** du dashboard Supabase (`user` est un mot réservé Postgres, d'où les guillemets doubles) :

```sql
insert into public."user" (id, display_name)
values ('<uuid-étape-1>', '<prénom ou surnom choisi>');

insert into public.user_role (user_id, role_id)
select '<uuid-étape-1>', id from public.role where name = 'admin';
```

`display_name` est soumis à une contrainte d'unicité (voir la résolution de
[Concevoir le modèle de données technique](https://github.com/ThomasGoetzmann/handball-asb/issues/7)) —
choisir un nom qui n'est pas déjà pris.

## Étape 3 — Générer un lien de connexion à usage unique

Depuis un poste avec `curl`, appeler l'API Admin Supabase avec la clé `service_role` :

```bash
curl -X POST 'https://<project-ref>.supabase.co/auth/v1/admin/generate_link' \
  -H "apikey: <service_role_key>" \
  -H "Authorization: Bearer <service_role_key>" \
  -H "Content-Type: application/json" \
  -d '{
    "type": "magiclink",
    "email": "<email-utilisé-étape-1>"
  }'
```

La réponse JSON contient `action_link` (le lien à usage unique).

⚠️ Ne jamais committer la clé `service_role`. La copier depuis *Project Settings → API* juste pour
cette commande, ne la sauvegarder dans aucun fichier versionné.

## Étape 4 — Transmettre le lien

Ouvrir ce lien dans le navigateur (ou le transmettre à la personne concernée) pour finaliser la
connexion. Le lien expire selon le réglage "Email OTP expiration" du projet Supabase (1h par défaut).

## Cas d'un admin supplémentaire ou d'une récupération d'accès

Même procédure, en sautant les étapes déjà faites :

- Si le compte Auth existe déjà (Étape 1 déjà faite) : passer directement à l'Étape 2 ou 3.
- Si la ligne `public.user` existe déjà mais sans le Rôle Admin : remplacer l'Étape 2 par :

  ```sql
  insert into public.user_role (user_id, role_id)
  select '<uuid>', id from public.role where name = 'admin';
  ```

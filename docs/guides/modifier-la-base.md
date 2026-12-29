# Modifier la base de données

Le schéma n'évolue que par migration. Ne pas modifier une migration déjà appliquée en production.

1. Créer la migration :

   ```bash
   supabase migration new nom_du_changement
   ```

2. Écrire le SQL dans le fichier créé sous `supabase/migrations`. Pour une nouvelle table : activer la RLS, écrire les policies avec `has_permission` (voir [ADR 0001](../adr/0001-rbac-role-permission-schema.md)).

3. Appliquer en local :

   ```bash
   supabase migration up
   ```

4. Couvrir le schéma et les règles d'accès par un test pgTAP dans `supabase/tests/`, puis :

   ```bash
   supabase test db
   ```

5. Vérifier que tout se rejoue depuis zéro (efface la base locale) :

   ```bash
   supabase db reset
   ```

6. Si des données de démo sont utiles, compléter `supabase/seed.sql`.

7. Reporter un nouveau terme métier dans [CONTEXT.md](../../CONTEXT.md).

La mise en production est décrite dans [Déployer](deployer.md).

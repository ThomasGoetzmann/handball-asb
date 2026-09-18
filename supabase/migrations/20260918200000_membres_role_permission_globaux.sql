-- Grille role_permission et écriture sur les Rôles globaux (issue #179, résolution #174) : le
-- Coach perd la gestion des Membres, le Responsable la gagne aux côtés de l'Admin, et une
-- nouvelle Permission gerer_roles_globaux autorise l'écriture directe sur user_role.

-- ════════════════════════════════════════════════════════════════════════
-- 1. Renommage creer_joueur → creer_utilisateur (le parcours Inscrire couvre les 4 Rôles)
-- ════════════════════════════════════════════════════════════════════════

update public.permission
set name = 'creer_utilisateur',
    description = 'Créer un nouvel Utilisateur (identité seule) — l''attribution du Rôle est gérée séparément par gerer_adhesions/gerer_roles_globaux dans le même appel atomique'
where name = 'creer_joueur';

-- ════════════════════════════════════════════════════════════════════════
-- 2. Nouvelle permission gerer_roles_globaux
-- ════════════════════════════════════════════════════════════════════════

insert into public.permission (name, category, description) values
  ('gerer_roles_globaux', 'Utilisateur', 'Attribuer/retirer un Rôle global (Bénévole, Responsable) à un Utilisateur — jamais le Rôle Admin, qui n''est jamais assignable via l''UI');

-- ════════════════════════════════════════════════════════════════════════
-- 3. Grille role_permission — Coach perd la gestion des Membres, Responsable la gagne
-- ════════════════════════════════════════════════════════════════════════

delete from public.role_permission rp
using public.role r, public.permission p
where rp.role_id = r.id
  and rp.permission_id = p.id
  and r.name = 'coach'
  and p.name in ('gerer_adhesions', 'creer_utilisateur');

insert into public.role_permission (role_id, permission_id)
select r.id, p.id
from (values
  ('manager', 'gerer_adhesions'),
  ('manager', 'creer_utilisateur'),
  ('manager', 'gerer_utilisateurs'),
  ('manager', 'gerer_roles_globaux'),
  ('admin', 'gerer_roles_globaux')
) as grid(role_name, permission_name)
join public.role r on r.name = grid.role_name
join public.permission p on p.name = grid.permission_name;

-- ════════════════════════════════════════════════════════════════════════
-- 4. Écriture sur user_role — RLS INSERT/DELETE gated par gerer_roles_globaux
-- ════════════════════════════════════════════════════════════════════════
-- Rôle Admin explicitement exclu au niveau policy (défense en profondeur, doublée par le trigger
-- garde-fou section 5) : jamais attribuable/retirable via l'app, quelle que soit la Permission.

create policy "user_role_insert_manager" on public.user_role
  for insert to authenticated
  with check (
    public.has_permission(auth.uid(), 'gerer_roles_globaux')
    and role_id in (select id from public.role where name <> 'admin')
  );

create policy "user_role_delete_manager" on public.user_role
  for delete to authenticated
  using (
    public.has_permission(auth.uid(), 'gerer_roles_globaux')
    and role_id in (select id from public.role where name <> 'admin')
  );

-- ════════════════════════════════════════════════════════════════════════
-- 5. Trigger garde-fou — bloque toute écriture cliente sur user_role visant le Rôle Admin
-- ════════════════════════════════════════════════════════════════════════
-- Même pattern que l'ancien user_is_admin_guard/prevent_is_admin_change() (init_schema.sql,
-- section 3.1, supprimé en migration RBAC) : le seul bypass légitime est service_role (scripts
-- SQL manuels), jamais l'app via PostgREST.

create function public.prevent_admin_role_change()
returns trigger
language plpgsql
as $$
declare
  v_role_id uuid := coalesce(new.role_id, old.role_id);
  v_role_name text;
begin
  select name into v_role_name from public.role where id = v_role_id;
  if v_role_name = 'admin' and coalesce(auth.role(), 'service_role') <> 'service_role' then
    raise exception 'Le Rôle Admin ne peut être attribué/retiré que manuellement (service_role), jamais via l''app';
  end if;
  return coalesce(new, old);
end;
$$;

create trigger user_role_admin_guard
before insert or delete on public.user_role
for each row execute function public.prevent_admin_role_change();

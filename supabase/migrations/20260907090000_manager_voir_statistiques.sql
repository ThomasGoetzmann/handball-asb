-- Le Responsable (Rôle global au Club, table user_role) reçoit voir_statistiques, comme l'Admin
-- (issue #159) : le sélecteur d'Équipe de l'écran Entraînement doit lister systématiquement
-- toutes les Équipes pour Admin ET Responsable, qui n'ont en général aucune Adhésion pour s'en
-- servir (voir has_permission() : Rôle global → accordé quel que soit p_team_id, donc bypass
-- complet sur team_select_member et les autres policies "_select_member").
insert into public.role_permission (role_id, permission_id)
select r.id, p.id
from public.role r, public.permission p
where r.name = 'manager' and p.name = 'voir_statistiques';

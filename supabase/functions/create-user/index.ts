// Edge Function "create-user" : création directe d'un Utilisateur (CONTEXT.md, issue #75),
// en remplacement du flux Invitation (#25/#51). Câblage Supabase réel — logique testée dans handler.ts.
//
// Autorisation : has_permission('creer_utilisateur') via RPC, avec un client scopé au JWT de l'appelant
// (issue #155/RBAC, résolution #174) — Rôle global (Admin/Responsable) uniquement depuis cette carte,
// l'Entraîneur n'a plus aucun accès à la gestion des Membres. Seule source de vérité : la même
// fonction SECURITY DEFINER que toutes les policies RLS du projet, jamais de logique de rôle dupliquée
// ici.
//
// Atomique (issue #181) : identité + Adhésions (membership) + Rôles globaux (user_role) posées à la
// suite dans le même appel de Function, toutes en service_role (RLS non pertinente pour un
// Utilisateur qui n'a pas encore de session). Pas de transaction SQL unique (pas de fonction RPC
// dédiée) — même niveau de garantie que le reste du projet, qui n'a jamais eu besoin de plus.
import "jsr:@supabase/functions-js/edge-runtime.d.ts";
import { createClient } from "jsr:@supabase/supabase-js@2";
import { createHandler, type CreateUserDeps } from "./handler.ts";

const SUPABASE_URL = Deno.env.get("SUPABASE_URL")!;
const SUPABASE_ANON_KEY = Deno.env.get("SUPABASE_ANON_KEY")!;
const SUPABASE_SERVICE_ROLE_KEY = Deno.env.get("SUPABASE_SERVICE_ROLE_KEY")!;

const deps: CreateUserDeps = {
  async isAuthorizedCaller(jwt) {
    const scopedClient = createClient(SUPABASE_URL, SUPABASE_ANON_KEY, {
      global: { headers: { Authorization: `Bearer ${jwt}` } },
    });

    const { data: caller } = await scopedClient.auth.getUser(jwt);
    const callerId = caller?.user?.id;
    if (!callerId) {
      return false;
    }

    const { data: authorized } = await scopedClient.rpc("has_permission", {
      p_user_id: callerId,
      p_permission_name: "creer_utilisateur",
    });
    return authorized === true;
  },

  async createUser(email, displayName, roles) {
    const adminClient = createClient(SUPABASE_URL, SUPABASE_SERVICE_ROLE_KEY);
    const { data, error } = await adminClient.auth.admin.createUser({ email, email_confirm: true });
    if (error || !data?.user?.id) {
      return { error: error?.message ?? "Échec de création de l'Utilisateur" };
    }
    const userId = data.user.id;

    const { error: insertError } = await adminClient
      .from("user")
      .insert({ id: userId, display_name: displayName });
    if (insertError) {
      return { error: insertError.message };
    }

    // Résout les role_id par nom (table role, issue #155/RBAC) : seulement ceux réellement
    // utilisés par cette création, pour ne pas résoudre les 5 Rôles à chaque appel.
    const roleNames = [
      ...(roles.playerTeamIds.length > 0 ? ["player"] : []),
      ...(roles.coachTeamIds.length > 0 ? ["coach"] : []),
      ...roles.globalRoles,
    ];
    const { data: roleRows, error: roleError } = await adminClient
      .from("role")
      .select("id, name")
      .in("name", roleNames);
    if (roleError) {
      return { error: roleError.message };
    }
    const roleIdByName = new Map((roleRows ?? []).map((r) => [r.name as string, r.id as string]));

    const memberships = [
      ...roles.playerTeamIds.map((teamId) => ({ user_id: userId, team_id: teamId, role_id: roleIdByName.get("player") })),
      ...roles.coachTeamIds.map((teamId) => ({ user_id: userId, team_id: teamId, role_id: roleIdByName.get("coach") })),
    ];
    if (memberships.length > 0) {
      const { error: membershipError } = await adminClient.from("membership").insert(memberships);
      if (membershipError) {
        return { error: membershipError.message };
      }
    }

    if (roles.globalRoles.length > 0) {
      const userRoles = roles.globalRoles.map((name) => ({ user_id: userId, role_id: roleIdByName.get(name) }));
      const { error: userRoleError } = await adminClient.from("user_role").insert(userRoles);
      if (userRoleError) {
        return { error: userRoleError.message };
      }
    }

    return { id: userId };
  },
};

Deno.serve(createHandler(deps));

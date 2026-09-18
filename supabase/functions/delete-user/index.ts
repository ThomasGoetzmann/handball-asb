// Edge Function "delete-user" : supprime définitivement un Utilisateur fixture créé par les tests
// Playwright — jamais appelée depuis l'UI. Câblage Supabase réel — logique testée dans handler.ts.
//
// Autorisation : identique à create-user (Admin ou Responsable, résolution #174) — has_permission('creer_utilisateur')
// via RPC (issue #155/RBAC), même fonction SECURITY DEFINER que toutes les policies RLS du projet.
import "jsr:@supabase/functions-js/edge-runtime.d.ts";
import { createClient } from "jsr:@supabase/supabase-js@2";
import { createHandler, type DeleteUserDeps } from "./handler.ts";

const SUPABASE_URL = Deno.env.get("SUPABASE_URL")!;
const SUPABASE_ANON_KEY = Deno.env.get("SUPABASE_ANON_KEY")!;
const SUPABASE_SERVICE_ROLE_KEY = Deno.env.get("SUPABASE_SERVICE_ROLE_KEY")!;

const deps: DeleteUserDeps = {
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

  async deleteUser(userId) {
    const adminClient = createClient(SUPABASE_URL, SUPABASE_SERVICE_ROLE_KEY);

    // Les Adhésions ne sont jamais supprimées physiquement dans le parcours normal de l'app
    // (CONTEXT.md), mais bloquent la suppression de `user` (FK) : ici on supprime bien
    // l'identité entière d'un Utilisateur fixture, pas juste une Adhésion.
    const { error: membershipError } = await adminClient.from("membership").delete().eq("user_id", userId);
    if (membershipError) {
      return { error: membershipError.message };
    }

    // Rôles globaux (user_role, issue #179) : même contrainte FK que membership (pas de cascade),
    // et depuis l'Inscrire atomique (issue #181) un Utilisateur fixture peut désormais en porter un.
    const { error: userRoleError } = await adminClient.from("user_role").delete().eq("user_id", userId);
    if (userRoleError) {
      return { error: userRoleError.message };
    }

    // Cascade vers public.user (FK on delete cascade, migration init_schema).
    const { error: authError } = await adminClient.auth.admin.deleteUser(userId);
    if (authError) {
      return { error: authError.message };
    }

    return { ok: true };
  },
};

Deno.serve(createHandler(deps));

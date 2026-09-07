// Edge Function "set-user-blocked" : pose/retire le Blocage d'un Utilisateur (CONTEXT.md, issue #75).
// Câblage Supabase réel — logique testée dans handler.ts.
//
// Autorisation : has_permission('gerer_utilisateurs') via RPC (issue #155/RBAC), même fonction
// SECURITY DEFINER que toutes les policies RLS du projet.
//
// ban_duration '876000h' (~100 ans) : pas de valeur "infini" native côté GoTrue pour bannir un
// compte — cette durée sert de convention "indéfiniment", jusqu'à déblocage explicite.
import "jsr:@supabase/functions-js/edge-runtime.d.ts";
import { createClient } from "jsr:@supabase/supabase-js@2";
import { createHandler, type SetUserBlockedDeps } from "./handler.ts";

const SUPABASE_URL = Deno.env.get("SUPABASE_URL")!;
const SUPABASE_ANON_KEY = Deno.env.get("SUPABASE_ANON_KEY")!;
const SUPABASE_SERVICE_ROLE_KEY = Deno.env.get("SUPABASE_SERVICE_ROLE_KEY")!;

const BAN_DURATION_BLOCKED = "876000h";
const BAN_DURATION_UNBLOCKED = "none";

const deps: SetUserBlockedDeps = {
  async isAdminCaller(jwt) {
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
      p_permission_name: "gerer_utilisateurs",
    });
    return authorized === true;
  },

  async setUserBlocked(userId, blocked) {
    const adminClient = createClient(SUPABASE_URL, SUPABASE_SERVICE_ROLE_KEY);
    const { error: authError } = await adminClient.auth.admin.updateUserById(userId, {
      ban_duration: blocked ? BAN_DURATION_BLOCKED : BAN_DURATION_UNBLOCKED,
    });
    if (authError) {
      return { error: authError.message };
    }

    const { error: updateError } = await adminClient.from("user").update({ blocked }).eq("id", userId);
    if (updateError) {
      return { error: updateError.message };
    }

    return { ok: true };
  },
};

Deno.serve(createHandler(deps));

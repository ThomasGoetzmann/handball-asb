// Edge Function "create-user" : création directe d'un Utilisateur (CONTEXT.md, issue #75),
// en remplacement du flux Invitation (#25/#51). Câblage Supabase réel — logique testée dans handler.ts.
//
// Autorisation : vérifiée en relisant `user`/`membership` avec un client scopé au JWT de
// l'appelant, donc soumis aux policies RLS existantes (`user_select_authenticated`,
// `membership_select_member`) — la lecture réussie fait foi, pas de logique de rôle dupliquée ici.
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

    const { data: user } = await scopedClient.from("user").select("is_admin").eq("id", callerId).maybeSingle();
    if (user?.is_admin) {
      return true;
    }

    const { data: memberships } = await scopedClient
      .from("membership")
      .select("id")
      .eq("user_id", callerId)
      .eq("role", "coach")
      .is("end_date", null)
      .limit(1);
    return (memberships?.length ?? 0) > 0;
  },

  async createUser(email, displayName) {
    const adminClient = createClient(SUPABASE_URL, SUPABASE_SERVICE_ROLE_KEY);
    const { data, error } = await adminClient.auth.admin.createUser({ email, email_confirm: true });
    if (error || !data?.user?.id) {
      return { error: error?.message ?? "Échec de création de l'Utilisateur" };
    }

    const { error: insertError } = await adminClient
      .from("user")
      .insert({ id: data.user.id, display_name: displayName });
    if (insertError) {
      return { error: insertError.message };
    }

    return { id: data.user.id };
  },
};

Deno.serve(createHandler(deps));

// Edge Function "delete-user" : supprime définitivement un Utilisateur fixture créé par les tests
// Playwright — jamais appelée depuis l'UI. Câblage Supabase réel — logique testée dans handler.ts.
//
// Autorisation : identique à create-user (Entraîneur actif ou Admin), vérifiée en relisant
// `user`/`membership` avec un client scopé au JWT de l'appelant, soumis aux policies RLS
// existantes — la lecture réussie fait foi, pas de logique de rôle dupliquée ici.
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

  async deleteUser(userId) {
    const adminClient = createClient(SUPABASE_URL, SUPABASE_SERVICE_ROLE_KEY);

    // Les Adhésions ne sont jamais supprimées physiquement dans le parcours normal de l'app
    // (CONTEXT.md), mais bloquent la suppression de `user` (FK) : ici on supprime bien
    // l'identité entière d'un Utilisateur fixture, pas juste une Adhésion.
    const { error: membershipError } = await adminClient.from("membership").delete().eq("user_id", userId);
    if (membershipError) {
      return { error: membershipError.message };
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

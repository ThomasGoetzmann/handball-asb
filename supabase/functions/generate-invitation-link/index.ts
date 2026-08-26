// Edge Function "generate-invitation-link" : génère le lien magique d'une Invitation
// (spec §5.1, ticket #25). Câblage Supabase réel — logique testée dans handler.ts.
//
// Autorisation : aucune logique de rôle ici. La ligne `invitation` visée est relue avec
// un client scopé au JWT de l'appelant, donc soumis à la policy RLS existante (migration
// #17) — la lecture réussie fait foi d'autorisation.
import "jsr:@supabase/functions-js/edge-runtime.d.ts";
import { createClient } from "jsr:@supabase/supabase-js@2";
import { createHandler, type InvitationLinkDeps } from "./handler.ts";

const SUPABASE_URL = Deno.env.get("SUPABASE_URL")!;
const SUPABASE_ANON_KEY = Deno.env.get("SUPABASE_ANON_KEY")!;
const SUPABASE_SERVICE_ROLE_KEY = Deno.env.get("SUPABASE_SERVICE_ROLE_KEY")!;

const deps: InvitationLinkDeps = {
  async readInvitationEmail(jwt, invitationId) {
    const scopedClient = createClient(SUPABASE_URL, SUPABASE_ANON_KEY, {
      global: { headers: { Authorization: `Bearer ${jwt}` } },
    });
    const { data } = await scopedClient
      .from("invitation")
      .select("email")
      .eq("id", invitationId)
      .maybeSingle();
    return data;
  },

  async generateMagicLink(email, redirectTo) {
    const adminClient = createClient(SUPABASE_URL, SUPABASE_SERVICE_ROLE_KEY);
    const { data, error } = await adminClient.auth.admin.generateLink({
      type: "magiclink",
      email,
      options: redirectTo ? { redirectTo } : undefined,
    });
    if (error || !data?.properties?.action_link) {
      return { error: error?.message ?? "Échec de génération du lien" };
    }
    return { action_link: data.properties.action_link };
  },
};

Deno.serve(createHandler(deps));

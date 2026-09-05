// Edge Function "season-anonymization" : Anonymisation RGPD des Réponses (Match + Entraînement)
// d'une Saison passée (CONTEXT.md § Anonymisation, issue #117). Câblage Supabase réel — logique
// testée dans handler.ts.
//
// Autorisation : vérifiée en relisant `user` avec un client scopé au JWT de l'appelant, donc
// soumis à `user_select_authenticated` — la lecture réussie fait foi, pas de logique dupliquée ici.
//
// anonymize_season_responses (service_role) : seule voie pour sortir des contraintes RLS
// normales de `response` (qui n'autorisent jamais un client à mettre son propre user_id à NULL) —
// voir supabase/migrations/20260905020000_season_anonymization.sql.
import "jsr:@supabase/functions-js/edge-runtime.d.ts";
import { createClient } from "jsr:@supabase/supabase-js@2";
import { createHandler, type SeasonAnonymizationDeps } from "./handler.ts";

const SUPABASE_URL = Deno.env.get("SUPABASE_URL")!;
const SUPABASE_ANON_KEY = Deno.env.get("SUPABASE_ANON_KEY")!;
const SUPABASE_SERVICE_ROLE_KEY = Deno.env.get("SUPABASE_SERVICE_ROLE_KEY")!;

const deps: SeasonAnonymizationDeps = {
  async getAdminCallerId(jwt) {
    const scopedClient = createClient(SUPABASE_URL, SUPABASE_ANON_KEY, {
      global: { headers: { Authorization: `Bearer ${jwt}` } },
    });

    const { data: caller } = await scopedClient.auth.getUser(jwt);
    const callerId = caller?.user?.id;
    if (!callerId) {
      return undefined;
    }

    const { data: user } = await scopedClient.from("user").select("is_admin").eq("id", callerId).maybeSingle();
    return user?.is_admin ? callerId : undefined;
  },

  async anonymizeSeason(seasonStartDate, performedBy) {
    const adminClient = createClient(SUPABASE_URL, SUPABASE_SERVICE_ROLE_KEY);
    const { data, error } = await adminClient.rpc("anonymize_season_responses", {
      p_season_start: seasonStartDate,
      p_performed_by: performedBy,
    });
    if (error) {
      return { error: error.message };
    }

    return { anonymizedCount: data as number };
  },
};

Deno.serve(createHandler(deps));

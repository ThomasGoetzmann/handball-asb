// Edge Function "trigger-ffhb-scraper" : relance manuelle du scraper FFHB depuis la page
// Administration (issue #120, décision #99). Câblage Supabase réel — logique testée dans handler.ts.
//
// Autorisation : has_permission('declencher_scraper') via RPC (issue #155/RBAC), même fonction
// SECURITY DEFINER que toutes les policies RLS du projet.
//
// GITHUB_SCRAPER_DISPATCH_PAT : PAT fine-grained (Actions: Read and write uniquement, repo
// handball-asb seul), jamais exposé côté client — voir checklist manuelle de l'issue #120.
import "jsr:@supabase/functions-js/edge-runtime.d.ts";
import { createClient } from "jsr:@supabase/supabase-js@2";
import { createHandler, type TriggerScraperDeps } from "./handler.ts";

const SUPABASE_URL = Deno.env.get("SUPABASE_URL")!;
const SUPABASE_ANON_KEY = Deno.env.get("SUPABASE_ANON_KEY")!;
const GITHUB_PAT = Deno.env.get("GITHUB_SCRAPER_DISPATCH_PAT")!;

// Seul repo concerné (pas de multi-club/multi-repo, CONTEXT.md) — pas besoin de configuration.
const GITHUB_REPO = "ThomasGoetzmann/handball-asb";
const WORKFLOW_FILE = "scraper-ffhb.yml";

const deps: TriggerScraperDeps = {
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
      p_permission_name: "declencher_scraper",
    });
    return authorized === true;
  },

  async dispatchScraperWorkflow() {
    // Try/catch nécessaire ici (contrairement au reste du fichier) : c'est le seul appel à un
    // service externe non-Supabase — un secret mal formé (ex. caractères invalides dans le PAT)
    // fait lever fetch() avant toute réponse, ce qui sortirait du handler sans les headers CORS
    // et afficherait une fausse erreur CORS côté navigateur au lieu du vrai message.
    try {
      const response = await fetch(
        `https://api.github.com/repos/${GITHUB_REPO}/actions/workflows/${WORKFLOW_FILE}/dispatches`,
        {
          method: "POST",
          headers: {
            Authorization: `Bearer ${GITHUB_PAT}`,
            Accept: "application/vnd.github+json",
            "Content-Type": "application/json",
            "X-GitHub-Api-Version": "2022-11-28",
          },
          body: JSON.stringify({ ref: "main" }),
        },
      );

      if (!response.ok) {
        return { error: `GitHub a répondu ${response.status}` };
      }

      return { ok: true };
    } catch (error) {
      return { error: error instanceof Error ? error.message : "Échec de l'appel à GitHub" };
    }
  },
};

Deno.serve(createHandler(deps));

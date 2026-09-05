// Logique pure de l'Edge Function "trigger-ffhb-scraper" (issue #120),
// isolée de son câblage Supabase (`index.ts`) pour rester testable sans stack Supabase réelle.
//
// Relance le scraper FFHB (workflow GitHub Actions scraper-ffhb.yml) depuis la page Administration,
// réservée à l'Admin (spec technique v1 §7.1).

const JSON_HEADERS = { "Content-Type": "application/json" };

const CORS_HEADERS = {
  "Access-Control-Allow-Origin": "*",
  "Access-Control-Allow-Headers": "authorization, x-client-info, apikey, content-type",
  "Access-Control-Allow-Methods": "POST, OPTIONS",
};

export interface TriggerScraperDeps {
  // Vérifie que l'appelant (JWT) porte le flag Admin.
  isAdminCaller(jwt: string): Promise<boolean>;
  // Déclenche le workflow GitHub Actions scraper-ffhb.yml (workflow_dispatch).
  dispatchScraperWorkflow(): Promise<{ ok: true } | { error: string }>;
}

export function createHandler(deps: TriggerScraperDeps) {
  return async function handleTriggerScraperRequest(req: Request): Promise<Response> {
    if (req.method === "OPTIONS") {
      return new Response(null, { status: 204, headers: CORS_HEADERS });
    }

    if (req.method !== "POST") {
      return new Response(JSON.stringify({ error: "Méthode non supportée" }), {
        status: 405,
        headers: { ...JSON_HEADERS, ...CORS_HEADERS },
      });
    }

    const authHeader = req.headers.get("Authorization");
    if (!authHeader) {
      return new Response(JSON.stringify({ error: "Authorization requis" }), {
        status: 401,
        headers: { ...JSON_HEADERS, ...CORS_HEADERS },
      });
    }

    const jwt = authHeader.replace(/^Bearer\s+/i, "");
    const isAdmin = await deps.isAdminCaller(jwt);
    if (!isAdmin) {
      return new Response(JSON.stringify({ error: "Réservé à l'Admin" }), {
        status: 403,
        headers: { ...JSON_HEADERS, ...CORS_HEADERS },
      });
    }

    const result = await deps.dispatchScraperWorkflow();
    if ("error" in result) {
      return new Response(JSON.stringify(result), {
        status: 400,
        headers: { ...JSON_HEADERS, ...CORS_HEADERS },
      });
    }

    return new Response(JSON.stringify(result), {
      status: 200,
      headers: { ...JSON_HEADERS, ...CORS_HEADERS },
    });
  };
}

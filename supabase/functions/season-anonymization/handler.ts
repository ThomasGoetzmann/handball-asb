// Logique pure de l'Edge Function "season-anonymization" (CONTEXT.md § Anonymisation, issue #117),
// isolée de son câblage Supabase (`index.ts`) pour rester testable sans stack Supabase réelle.
//
// Anonymisation RGPD des Saisons passées : action manuelle réservée à un Admin (jamais un
// Entraîneur, jamais automatique/cron), déclenchée depuis la section dédiée de l'écran Membres.

const JSON_HEADERS = { "Content-Type": "application/json" };

const CORS_HEADERS = {
  "Access-Control-Allow-Origin": "*",
  "Access-Control-Allow-Headers": "authorization, x-client-info, apikey, content-type",
  "Access-Control-Allow-Methods": "POST, OPTIONS",
};

export interface SeasonAnonymizationDeps {
  // Vérifie que l'appelant (JWT) est Admin ; retourne son id (pour performed_by) ou undefined sinon.
  getAdminCallerId(jwt: string): Promise<string | undefined>;
  // Exécute l'Anonymisation (RPC anonymize_season_responses, service_role).
  anonymizeSeason(
    seasonStartDate: string,
    performedBy: string,
  ): Promise<{ anonymizedCount: number } | { error: string }>;
}

export function createHandler(deps: SeasonAnonymizationDeps) {
  return async function handleSeasonAnonymizationRequest(req: Request): Promise<Response> {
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

    let seasonStartDate: string | undefined;
    try {
      const body = await req.json();
      seasonStartDate = typeof body?.seasonStartDate === "string" ? body.seasonStartDate : undefined;
    } catch {
      // body absent/invalide — géré ci-dessous (seasonStartDate manquant)
    }

    if (!seasonStartDate) {
      return new Response(JSON.stringify({ error: "seasonStartDate requis" }), {
        status: 400,
        headers: { ...JSON_HEADERS, ...CORS_HEADERS },
      });
    }

    const jwt = authHeader.replace(/^Bearer\s+/i, "");
    const adminCallerId = await deps.getAdminCallerId(jwt);
    if (!adminCallerId) {
      return new Response(JSON.stringify({ error: "Réservé à l'Admin" }), {
        status: 403,
        headers: { ...JSON_HEADERS, ...CORS_HEADERS },
      });
    }

    const result = await deps.anonymizeSeason(seasonStartDate, adminCallerId);
    if ("error" in result) {
      return new Response(JSON.stringify(result), {
        status: 400,
        headers: { ...JSON_HEADERS, ...CORS_HEADERS },
      });
    }

    return new Response(JSON.stringify({ ok: true, anonymizedCount: result.anonymizedCount }), {
      status: 200,
      headers: { ...JSON_HEADERS, ...CORS_HEADERS },
    });
  };
}

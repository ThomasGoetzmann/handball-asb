// Logique pure de l'Edge Function "set-user-blocked" (CONTEXT.md, issue #75),
// isolée de son câblage Supabase (`index.ts`) pour rester testable sans stack Supabase réelle.
//
// Blocage : flag global posé/retiré uniquement par un Admin (jamais un Entraîneur, CONTEXT.md).

const JSON_HEADERS = { "Content-Type": "application/json" };

const CORS_HEADERS = {
  "Access-Control-Allow-Origin": "*",
  "Access-Control-Allow-Headers": "authorization, x-client-info, apikey, content-type",
  "Access-Control-Allow-Methods": "POST, OPTIONS",
};

export interface SetUserBlockedDeps {
  // Vérifie que l'appelant (JWT) porte le flag Admin.
  isAdminCaller(jwt: string): Promise<boolean>;
  // Pose/retire le Blocage : `banned_until` côté Auth (service_role) + public.user.blocked.
  setUserBlocked(userId: string, blocked: boolean): Promise<{ ok: true } | { error: string }>;
}

export function createHandler(deps: SetUserBlockedDeps) {
  return async function handleSetUserBlockedRequest(req: Request): Promise<Response> {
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

    let userId: string | undefined;
    let blocked: boolean | undefined;
    try {
      const body = await req.json();
      userId = typeof body?.userId === "string" ? body.userId : undefined;
      blocked = typeof body?.blocked === "boolean" ? body.blocked : undefined;
    } catch {
      // body absent/invalide — géré ci-dessous (userId/blocked manquants)
    }

    if (!userId || blocked === undefined) {
      return new Response(JSON.stringify({ error: "userId et blocked requis" }), {
        status: 400,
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

    const result = await deps.setUserBlocked(userId, blocked);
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

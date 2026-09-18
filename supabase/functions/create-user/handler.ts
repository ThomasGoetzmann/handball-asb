// Logique pure de l'Edge Function "create-user" (spec/CONTEXT.md, issue #75),
// isolée de son câblage Supabase (`index.ts`) pour rester testable sans stack Supabase réelle.
//
// Remplace le flux Invitation (#25/#51) : un Utilisateur est désormais créé directement par un
// Admin ou un Responsable (résolution #174 — l'Entraîneur n'a plus accès à la gestion des
// Membres), sans aucune Adhésion à la création.

const JSON_HEADERS = { "Content-Type": "application/json" };

const CORS_HEADERS = {
  "Access-Control-Allow-Origin": "*",
  "Access-Control-Allow-Headers": "authorization, x-client-info, apikey, content-type",
  "Access-Control-Allow-Methods": "POST, OPTIONS",
};

export interface CreateUserDeps {
  // Vérifie que l'appelant (JWT) est Admin ou Responsable (résolution #174).
  isAuthorizedCaller(jwt: string): Promise<boolean>;
  // Crée l'identité Auth (service_role, email_confirm: true) et la ligne public.user.
  createUser(email: string, displayName: string): Promise<{ id: string } | { error: string }>;
}

export function createHandler(deps: CreateUserDeps) {
  return async function handleCreateUserRequest(req: Request): Promise<Response> {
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

    let email: string | undefined;
    let displayName: string | undefined;
    try {
      const body = await req.json();
      email = typeof body?.email === "string" ? body.email.trim() : undefined;
      displayName = typeof body?.displayName === "string" ? body.displayName.trim() : undefined;
    } catch {
      // body absent/invalide — géré ci-dessous (email/displayName manquants)
    }

    if (!email || !displayName) {
      return new Response(JSON.stringify({ error: "email et displayName requis" }), {
        status: 400,
        headers: { ...JSON_HEADERS, ...CORS_HEADERS },
      });
    }

    const jwt = authHeader.replace(/^Bearer\s+/i, "");
    const authorized = await deps.isAuthorizedCaller(jwt);
    if (!authorized) {
      return new Response(JSON.stringify({ error: "Réservé à l'Admin/Responsable" }), {
        status: 403,
        headers: { ...JSON_HEADERS, ...CORS_HEADERS },
      });
    }

    const result = await deps.createUser(email, displayName);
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

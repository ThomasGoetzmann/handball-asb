// Logique pure de l'Edge Function "delete-user" : jamais appelée depuis l'UI (pas de bouton
// "Supprimer", CONTEXT.md — un Utilisateur/Adhésion réel n'est jamais supprimé physiquement).
// Sert uniquement au nettoyage des Utilisateurs fixtures créés par les tests Playwright
// (MembersScreenTests), isolée de son câblage Supabase (`index.ts`) pour rester testable sans
// stack Supabase réelle.

const JSON_HEADERS = { "Content-Type": "application/json" };

const CORS_HEADERS = {
  "Access-Control-Allow-Origin": "*",
  "Access-Control-Allow-Headers": "authorization, x-client-info, apikey, content-type",
  "Access-Control-Allow-Methods": "POST, OPTIONS",
};

export interface DeleteUserDeps {
  // Même autorisation que create-user (Entraîneur actif sur n'importe quelle Équipe, ou Admin) :
  // qui peut créer un Utilisateur peut défaire son erreur.
  isAuthorizedCaller(jwt: string): Promise<boolean>;
  // Supprime les Adhésions puis l'identité Auth (service_role) — cascade vers public.user.
  deleteUser(userId: string): Promise<{ ok: true } | { error: string }>;
}

export function createHandler(deps: DeleteUserDeps) {
  return async function handleDeleteUserRequest(req: Request): Promise<Response> {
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
    try {
      const body = await req.json();
      userId = typeof body?.userId === "string" ? body.userId : undefined;
    } catch {
      // body absent/invalide — géré ci-dessous (userId manquant)
    }

    if (!userId) {
      return new Response(JSON.stringify({ error: "userId requis" }), {
        status: 400,
        headers: { ...JSON_HEADERS, ...CORS_HEADERS },
      });
    }

    const jwt = authHeader.replace(/^Bearer\s+/i, "");
    const authorized = await deps.isAuthorizedCaller(jwt);
    if (!authorized) {
      return new Response(JSON.stringify({ error: "Réservé à l'Entraîneur/Admin" }), {
        status: 403,
        headers: { ...JSON_HEADERS, ...CORS_HEADERS },
      });
    }

    const result = await deps.deleteUser(userId);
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

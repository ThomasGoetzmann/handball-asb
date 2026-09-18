// Logique pure de l'Edge Function "create-user" (spec/CONTEXT.md, issue #75),
// isolée de son câblage Supabase (`index.ts`) pour rester testable sans stack Supabase réelle.
//
// Remplace le flux Invitation (#25/#51) : un Utilisateur est désormais créé directement par un
// Admin ou un Responsable (résolution #174 — l'Entraîneur n'a plus accès à la gestion des
// Membres), sans aucune Adhésion à la création.
//
// Réécriture atomique (issue #181, parcours Inscrire) : l'identité et ses Rôles — Adhésions
// Joueur/Entraîneur (playerTeamIds/coachTeamIds) et/ou Rôles globaux Bénévole/Responsable
// (globalRoles) — sont créés dans le même appel, jamais en plusieurs étapes séparées. Un
// Utilisateur ne peut jamais être créé sans au moins un Rôle ; le Rôle Admin n'est jamais
// assignable ici (UI, et doublé par la policy RLS/le trigger garde-fou sur user_role, #179).

const JSON_HEADERS = { "Content-Type": "application/json" };

const CORS_HEADERS = {
  "Access-Control-Allow-Origin": "*",
  "Access-Control-Allow-Headers": "authorization, x-client-info, apikey, content-type",
  "Access-Control-Allow-Methods": "POST, OPTIONS",
};

// Rôles globaux assignables via Inscrire (jamais 'admin', voir plus haut).
export interface CreateUserRoles {
  playerTeamIds: string[];
  coachTeamIds: string[];
  globalRoles: string[];
}

export interface CreateUserDeps {
  // Vérifie que l'appelant (JWT) est Admin ou Responsable (résolution #174).
  isAuthorizedCaller(jwt: string): Promise<boolean>;
  // Crée l'identité Auth (service_role, email_confirm: true), la ligne public.user, et ses
  // Adhésions/Rôles globaux (roles) dans le même appel.
  createUser(
    email: string,
    displayName: string,
    roles: CreateUserRoles,
  ): Promise<{ id: string } | { error: string }>;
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
    let playerTeamIds: string[] = [];
    let coachTeamIds: string[] = [];
    let globalRoles: string[] = [];
    try {
      const body = await req.json();
      email = typeof body?.email === "string" ? body.email.trim() : undefined;
      displayName = typeof body?.displayName === "string" ? body.displayName.trim() : undefined;
      playerTeamIds = Array.isArray(body?.playerTeamIds) ? body.playerTeamIds : [];
      coachTeamIds = Array.isArray(body?.coachTeamIds) ? body.coachTeamIds : [];
      globalRoles = Array.isArray(body?.globalRoles) ? body.globalRoles : [];
    } catch {
      // body absent/invalide — géré ci-dessous (email/displayName manquants)
    }

    if (!email || !displayName) {
      return new Response(JSON.stringify({ error: "email et displayName requis" }), {
        status: 400,
        headers: { ...JSON_HEADERS, ...CORS_HEADERS },
      });
    }

    if (playerTeamIds.length === 0 && coachTeamIds.length === 0 && globalRoles.length === 0) {
      return new Response(JSON.stringify({ error: "Au moins un Rôle est requis" }), {
        status: 400,
        headers: { ...JSON_HEADERS, ...CORS_HEADERS },
      });
    }

    if (globalRoles.includes("admin")) {
      return new Response(JSON.stringify({ error: "Le Rôle Admin n'est jamais assignable via l'app" }), {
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

    const result = await deps.createUser(email, displayName, { playerTeamIds, coachTeamIds, globalRoles });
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

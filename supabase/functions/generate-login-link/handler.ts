// Logique pure de l'Edge Function "generate-login-link" (reconnexion self-service, issue #53),
// isolée de son câblage Supabase (`index.ts`) pour rester testable sans stack Supabase réelle.
//
// ⚠️ Compromis de sécurité v1 assumé, à revoir en v2 (voir ticket de suivi #34) :
// cette Function ne vérifie pas que l'appelant possède la boîte mail de `email`,
// elle renvoie directement un secret équivalent (hashed_token) à qui le demande.
// Accepté pour la v1 (club de ~30 personnes, risque faible/modéré — cf. CLAUDE.md).

const JSON_HEADERS = { "Content-Type": "application/json" };

const CORS_HEADERS = {
  "Access-Control-Allow-Origin": "*",
  "Access-Control-Allow-Headers": "authorization, x-client-info, apikey, content-type",
  "Access-Control-Allow-Methods": "POST, OPTIONS",
};

export interface LoginLinkDeps {
  // Génère le jeton de connexion via un client `service_role`. `unknown_email` distingue
  // un email qui n'existe pas dans auth.users (l'appelant doit demander une Invitation)
  // d'un échec technique — voir `index.ts` pour pourquoi `type: "recovery"` (jamais
  // `magiclink`) est indispensable pour obtenir cette distinction sans créer de compte.
  generateLoginToken(
    email: string,
    redirectTo?: string,
  ): Promise<{ hashed_token: string } | { error: string; unknown_email: boolean }>;
}

export function createHandler(deps: LoginLinkDeps) {
  return async function handleLoginLinkRequest(req: Request): Promise<Response> {
    if (req.method === "OPTIONS") {
      return new Response(null, { status: 204, headers: CORS_HEADERS });
    }

    if (req.method !== "POST") {
      return new Response(JSON.stringify({ error: "Méthode non supportée" }), {
        status: 405,
        headers: { ...JSON_HEADERS, ...CORS_HEADERS },
      });
    }

    let email: string | undefined;
    let redirectTo: string | undefined;
    try {
      const body = await req.json();
      email = typeof body?.email === "string" ? body.email.trim() : undefined;
      redirectTo = typeof body?.redirectTo === "string" ? body.redirectTo : undefined;
    } catch {
      // body absent/invalide — géré ci-dessous (email manquant)
    }

    if (!email) {
      return new Response(JSON.stringify({ error: "email requis" }), {
        status: 400,
        headers: { ...JSON_HEADERS, ...CORS_HEADERS },
      });
    }

    const tokenResult = await deps.generateLoginToken(email, redirectTo);
    if ("error" in tokenResult) {
      return new Response(JSON.stringify(tokenResult), {
        status: 400,
        headers: { ...JSON_HEADERS, ...CORS_HEADERS },
      });
    }

    return new Response(JSON.stringify(tokenResult), {
      status: 200,
      headers: { ...JSON_HEADERS, ...CORS_HEADERS },
    });
  };
}

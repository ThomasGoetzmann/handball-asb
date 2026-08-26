// Logique pure de l'Edge Function "generate-invitation-link" (spec §5.1, ticket #25),
// isolée de son câblage Supabase (`index.ts`) pour rester testable sans stack Supabase réelle.

const JSON_HEADERS = { "Content-Type": "application/json" };

const CORS_HEADERS = {
  "Access-Control-Allow-Origin": "*",
  "Access-Control-Allow-Headers": "authorization, x-client-info, apikey, content-type",
  "Access-Control-Allow-Methods": "POST, OPTIONS",
};

export interface InvitationLinkDeps {
  // Relit la ligne `invitation` visée avec un client scopé au JWT de l'appelant.
  // `null` si la ligne n'est pas visible (RLS) ou n'existe pas : les deux cas sont
  // volontairement indistingables, la RLS faisant foi d'autorisation (spec §5.1).
  readInvitationEmail(jwt: string, invitationId: string): Promise<{ email: string } | null>;
  // Génère le lien magique via un client `service_role` distinct. `redirectTo` (origine de
  // l'app côté appelant, ex. LoginLinkClient) évite de retomber sur le "Site URL" par défaut
  // du projet Supabase, qui ne correspond pas forcément à l'app réellement déployée.
  generateMagicLink(email: string, redirectTo?: string): Promise<{ action_link: string } | { error: string }>;
}

export function createHandler(deps: InvitationLinkDeps) {
  return async function handleInvitationLinkRequest(req: Request): Promise<Response> {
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

    let invitationId: string | undefined;
    let redirectTo: string | undefined;
    try {
      const body = await req.json();
      invitationId = typeof body?.invitationId === "string" ? body.invitationId : undefined;
      redirectTo = typeof body?.redirectTo === "string" ? body.redirectTo : undefined;
    } catch {
      // body absent/invalide — géré ci-dessous (invitationId manquant)
    }

    if (!invitationId) {
      return new Response(JSON.stringify({ error: "invitationId requis" }), {
        status: 400,
        headers: { ...JSON_HEADERS, ...CORS_HEADERS },
      });
    }

    const jwt = authHeader.replace(/^Bearer\s+/i, "");
    const invitation = await deps.readInvitationEmail(jwt, invitationId);
    if (!invitation) {
      return new Response(JSON.stringify({ error: "Invitation introuvable ou accès refusé" }), {
        status: 403,
        headers: { ...JSON_HEADERS, ...CORS_HEADERS },
      });
    }

    const linkResult = await deps.generateMagicLink(invitation.email, redirectTo);
    if ("error" in linkResult) {
      return new Response(JSON.stringify(linkResult), {
        status: 400,
        headers: { ...JSON_HEADERS, ...CORS_HEADERS },
      });
    }

    return new Response(JSON.stringify(linkResult), {
      status: 200,
      headers: { ...JSON_HEADERS, ...CORS_HEADERS },
    });
  };
}

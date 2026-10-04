// Logique pure de l'Edge Function "login" (Connexion par email seul ou email + mot de passe facultatif,
// voir docs/adr/0002), isolée de son câblage Supabase (`index.ts`) pour rester testable sans stack
// Supabase réelle. Successeur de "generate-login-link" (issue #53), conservée telle quelle pour les
// anciennes versions de l'application : elle ne connaît pas le mot de passe.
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
  // Alias de saisie (ex. « admin ») → email du compte, ou null si `identifier` n'est pas un alias.
  // Résolu côté serveur pour que l'email ne transite jamais par le navigateur.
  resolveAlias(identifier: string): string | null;
  // Vrai si le compte exige un mot de passe (marqueur explicite, pas la simple présence d'un hash :
  // GoTrue en pose un aléatoire sur tous les comptes) : l'email seul est alors refusé.
  hasPassword(email: string): Promise<boolean>;
  verifyPassword(email: string, password: string): Promise<boolean>;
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
    let password: string | undefined;
    try {
      const body = await req.json();
      email = typeof body?.email === "string" ? body.email.trim() : undefined;
      redirectTo = typeof body?.redirectTo === "string" ? body.redirectTo : undefined;
      password = typeof body?.password === "string" && body.password !== "" ? body.password : undefined;
    } catch {
      // body absent/invalide — géré ci-dessous (email manquant)
    }

    if (!email) {
      return new Response(JSON.stringify({ error: "email requis" }), {
        status: 400,
        headers: { ...JSON_HEADERS, ...CORS_HEADERS },
      });
    }

    // Un alias (ex. « admin ») se résout en email côté serveur uniquement : `email` ne sert plus
    // qu'à la suite du traitement, jamais à la réponse.
    const aliasEmail = deps.resolveAlias(email);
    email = aliasEmail ?? email;

    // Contrairement à un email réel (mot de passe opt-in), l'alias ne donne jamais accès par
    // email seul : un compte sans mot de passe est refusé plutôt que connecté.
    if (aliasEmail !== null && !(await deps.hasPassword(email))) {
      return new Response(JSON.stringify({ error: "Compte non configuré : mot de passe manquant" }), {
        status: 400,
        headers: { ...JSON_HEADERS, ...CORS_HEADERS },
      });
    }

    if (password === undefined && await deps.hasPassword(email)) {
      return new Response(JSON.stringify({ error: "Mot de passe requis", password_required: true }), {
        status: 400,
        headers: { ...JSON_HEADERS, ...CORS_HEADERS },
      });
    }

    if (password !== undefined && !(await deps.verifyPassword(email, password))) {
      return new Response(JSON.stringify({ error: "Identifiant ou mot de passe incorrect" }), {
        status: 401,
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

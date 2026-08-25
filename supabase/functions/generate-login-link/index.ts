// Edge Function "generate-login-link" — connexion normale (lien magique) sans passer par un
// serveur d'email (ni le mailer intégré Supabase, très limité en volume, ni un SMTP externe
// Resend/Brevo). Décision prise en discutant l'issue #19 : éviter toute dépendance SMTP pour la
// v1, y compris pour la reconnexion normale — pas seulement pour l'Invitation (spec §5, qui avait
// déjà cette contrainte).
//
// ⚠️ Compromis de sécurité v1 assumé, à revoir en v2 (voir ticket de suivi) : cette Function ne
// vérifie PAS que l'appelant possède la boîte mail de `email`, ni qu'il a un droit quelconque sur
// ce joueur — elle renvoie directement le lien de connexion à qui le demande. Accepté pour la v1 :
// club de ~30 personnes, tolérance au risque déjà posée comme faible/modérée (spec CLAUDE.md :
// "vol d'un token/lien = pas grave").
//
// Utilise `service_role` (clé jamais exposée au navigateur — variable d'env auto-injectée par
// Supabase pour toute Edge Function) pour appeler `admin.generateLink`, qui NE déclenche aucun
// envoi d'email (contrairement à `signInWithOtp`).
import "jsr:@supabase/functions-js/edge-runtime.d.ts";
import { createClient } from "jsr:@supabase/supabase-js@2";

const JSON_HEADERS = { "Content-Type": "application/json" };

// Appelée depuis le navigateur (app Blazor WASM) sur une origine différente de celle du projet
// Supabase (ex. localhost en dev, Azure Static Web Apps en prod) : le navigateur envoie d'abord
// une requête OPTIONS de préflight CORS, qu'il faut satisfaire explicitement.
const CORS_HEADERS = {
  "Access-Control-Allow-Origin": "*",
  "Access-Control-Allow-Headers": "authorization, x-client-info, apikey, content-type",
  "Access-Control-Allow-Methods": "POST, OPTIONS",
};

Deno.serve(async (req: Request) => {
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

  const admin = createClient(
    Deno.env.get("SUPABASE_URL")!,
    Deno.env.get("SUPABASE_SERVICE_ROLE_KEY")!,
  );

  const { data, error } = await admin.auth.admin.generateLink({
    type: "magiclink",
    email,
    options: redirectTo ? { redirectTo } : undefined,
  });

  if (error || !data?.properties?.action_link) {
    return new Response(JSON.stringify({ error: error?.message ?? "Échec de génération du lien" }), {
      status: 400,
      headers: { ...JSON_HEADERS, ...CORS_HEADERS },
    });
  }

  return new Response(JSON.stringify({ action_link: data.properties.action_link }), {
    status: 200,
    headers: { ...JSON_HEADERS, ...CORS_HEADERS },
  });
});

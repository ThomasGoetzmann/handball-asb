// Edge Function "generate-login-link" : reconnexion self-service (issue #53), sans serveur
// d'email (ni mailer Supabase, limité en volume, ni SMTP externe type Resend/Brevo — décision #19).
// Câblage Supabase réel — logique testée dans handler.ts.
//
// ⚠️ Compromis de sécurité v1 assumé, à revoir en v2 (voir ticket de suivi #34) :
// cette Function ne vérifie pas que l'appelant possède la boîte mail de `email`,
// elle renvoie directement un secret équivalent (hashed_token) à qui le demande.
// Accepté pour la v1 (club de ~30 personnes, risque faible/modéré — cf. CLAUDE.md).
//
// ⚠️ `type: "recovery"`, jamais `"magiclink"` : contrairement à `"magiclink"`, GoTrue échoue
// proprement (user_not_found) pour un email inconnu au lieu de créer silencieusement un compte
// (bug constaté après coup — voir la résolution de l'issue #53). Les deux types partagent le
// même hashed_token (colonne recovery_token) et se vérifient de la même façon côté client
// (VerifyTokenHash(..., EmailOtpType.MagicLink)), donc aucun changement côté C#.
//
// Utilise `service_role` (jamais exposée au navigateur) pour appeler `admin.generateLink`,
// qui ne déclenche aucun envoi d'email (contrairement à `signInWithOtp`).
import "jsr:@supabase/functions-js/edge-runtime.d.ts";
import { createClient } from "jsr:@supabase/supabase-js@2";
import { createHandler, type LoginLinkDeps } from "./handler.ts";

const SUPABASE_URL = Deno.env.get("SUPABASE_URL")!;
const SUPABASE_SERVICE_ROLE_KEY = Deno.env.get("SUPABASE_SERVICE_ROLE_KEY")!;

const deps: LoginLinkDeps = {
  async generateLoginToken(email, redirectTo) {
    const admin = createClient(SUPABASE_URL, SUPABASE_SERVICE_ROLE_KEY);
    const { data, error } = await admin.auth.admin.generateLink({
      type: "recovery",
      email,
      options: redirectTo ? { redirectTo } : undefined,
    });

    if (error) {
      return { error: error.message, unknown_email: error.code === "user_not_found" };
    }
    if (!data?.properties?.hashed_token) {
      return { error: "Échec de génération du lien", unknown_email: false };
    }
    return { hashed_token: data.properties.hashed_token };
  },
};

Deno.serve(createHandler(deps));

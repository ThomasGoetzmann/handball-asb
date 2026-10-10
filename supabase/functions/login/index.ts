// Edge Function "login" (ex-"generate-login-link", retirée) : reconnexion self-service (issue #53), sans serveur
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
// Mot de passe facultatif par Utilisateur et alias de saisie (« admin », « entr ») : voir docs/adr/0002 et handler.ts.
//
// Utilise `service_role` (jamais exposée au navigateur) pour appeler `admin.generateLink`,
// qui ne déclenche aucun envoi d'email (contrairement à `signInWithOtp`).
import "jsr:@supabase/functions-js/edge-runtime.d.ts";
import { createClient } from "jsr:@supabase/supabase-js@2";
import { createAliasResolver, parseLoginAliases } from "./alias.ts";
import { createHandler, type LoginLinkDeps } from "./handler.ts";

const SUPABASE_URL = Deno.env.get("SUPABASE_URL")!;
const SUPABASE_SERVICE_ROLE_KEY = Deno.env.get("SUPABASE_SERVICE_ROLE_KEY")!;
const SUPABASE_ANON_KEY = Deno.env.get("SUPABASE_ANON_KEY")!;
// Emails derrière les alias (« admin », « entr »...) : secrets serveur (`supabase secrets set`), jamais
// envoyés au navigateur. `LOGIN_ALIASES` est un JSON `{"alias": "email"}` ; `ADMIN_LOGIN_EMAIL`
// (ancien secret) reste lu pour « admin ». Absents → aucun alias ne résout.
const LOGIN_ALIASES = Deno.env.get("LOGIN_ALIASES");
const ADMIN_LOGIN_EMAIL = Deno.env.get("ADMIN_LOGIN_EMAIL");

const deps: LoginLinkDeps = {
  resolveAlias: createAliasResolver(parseLoginAliases(LOGIN_ALIASES, ADMIN_LOGIN_EMAIL)),

  // « A un mot de passe » = marqueur explicite `password_required` (jamais `encrypted_password`,
  // que GoTrue remplit pour tous les comptes). Échec fermé : une erreur RPC lève (→ 500) au lieu
  // de renvoyer false, qui laisserait passer l'email seul sur un compte protégé.
  async hasPassword(email) {
    const admin = createClient(SUPABASE_URL, SUPABASE_SERVICE_ROLE_KEY);
    const { data, error } = await admin.rpc("user_requires_password", { p_email: email });
    if (error) {
      throw new Error(`user_requires_password a échoué : ${error.message}`);
    }
    return data === true;
  },

  // Vérification faite par GoTrue (bcrypt) avec la clé anon, comme le ferait le navigateur, sans
  // persister de session : seul le succès/échec nous intéresse, la session réelle est établie
  // ensuite par le client via le hashed_token.
  async verifyPassword(email, password) {
    const client = createClient(SUPABASE_URL, SUPABASE_ANON_KEY, { auth: { persistSession: false } });
    const { error } = await client.auth.signInWithPassword({ email, password });
    return error === null;
  },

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

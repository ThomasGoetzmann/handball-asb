#!/usr/bin/env bash
# Lance l'app en pointant sur la base Supabase locale (wwwroot/appsettings.Development.json).
# Démarre aussi la stack Supabase et ses Edge Functions (login, notify-selection, ...), arrêtées
# à la fermeture du script.
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
PROJECT="$REPO_ROOT/src/HandballAsb.Web/"
FUNCTIONS_ENV="$REPO_ROOT/supabase/functions/.env"
FUNCTIONS_URL="http://127.0.0.1:54321/functions/v1/login"

cd "$REPO_ROOT"

# Clés VAPID jetables pour le push en local (notify-selection et send-reminders refusent de
# démarrer sans). Fichier ignoré par git ; supprimer pour en régénérer.
if [[ ! -f "$FUNCTIONS_ENV" ]]; then
    echo "Génération de $FUNCTIONS_ENV (clés VAPID locales jetables)..."
    deno eval '
        const b64url = (bytes) => btoa(String.fromCharCode(...bytes)).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "");
        const { publicKey, privateKey } = await crypto.subtle.generateKey({ name: "ECDSA", namedCurve: "P-256" }, true, ["sign"]);
        const pub = new Uint8Array(await crypto.subtle.exportKey("raw", publicKey));
        const priv = (await crypto.subtle.exportKey("jwk", privateKey)).d;
        console.log(`VAPID_PUBLIC_KEY=${b64url(pub)}\nVAPID_PRIVATE_KEY=${priv}\nVAPID_SUBJECT=mailto:dev@example.test`);
    ' > "$FUNCTIONS_ENV"
fi

supabase start > /dev/null

# La stack peut tourner sans le runtime des Edge Functions : le login (Function `login`) échouerait
# alors en 503. `functions serve` le fournit, avec rechargement à chaud.
supabase functions serve --env-file "$FUNCTIONS_ENV" > /dev/null 2>&1 &
FUNCTIONS_PID=$!
trap 'kill "$FUNCTIONS_PID" 2>/dev/null || true' EXIT

echo "Attente des Edge Functions..."
for _ in $(seq 1 60); do
    status=$(curl -s -o /dev/null -w '%{http_code}' -X OPTIONS "$FUNCTIONS_URL" || true)
    [[ "$status" == "204" ]] && break
    sleep 1
done
if [[ "$status" != "204" ]]; then
    echo "Les Edge Functions ne répondent pas (dernier statut : $status)." >&2
    exit 1
fi

rm -rf "$PROJECT/bin" "$PROJECT/obj"
dotnet clean "$PROJECT"
dotnet build "$PROJECT"
dotnet run --project "$PROJECT" --launch-profile dev

#!/usr/bin/env bash
# Lance un test manuel de la Function send-test-reminder (issues #102/#103) : déclenche
# soi-même l'envoi d'une notification "rappel non-répondants" vers un destinataire précis,
# sans attendre le passage du job pg_cron. Voir supabase/functions/send-test-reminder/index.ts.
set -euo pipefail

usage() {
  cat <<EOF
Usage : $(basename "$0") <email> [type] [rdvId]

  email  obligatoire — destinataire du test.
  type   optionnel, défaut "match" — "match" ou "training".
  rdvId  optionnel — force un Match/Entraînement précis plutôt que le
         prochain à venir (choisi automatiquement par défaut).

Exemples :
  $(basename "$0") thomas.goetzmann@gmail.com
  $(basename "$0") thomas.goetzmann@gmail.com training
  $(basename "$0") thomas.goetzmann@gmail.com match <uuid>
EOF
}

if [[ $# -eq 0 ]]; then
  usage
  exit 1
fi

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"
ENV_FILE="$REPO_ROOT/.env"

if [[ ! -f "$ENV_FILE" ]]; then
  echo "Erreur : $ENV_FILE introuvable. Crée-le à la racine du repo avec au moins :" >&2
  echo "  SUPABASE_URL=https://<projet>.supabase.co" >&2
  echo "  CRON_SECRET=<secret de la Function send-reminders>" >&2
  exit 1
fi

set -a
# shellcheck source=/dev/null
source "$ENV_FILE"
set +a

if [[ -z "${SUPABASE_URL:-}" ]]; then
  echo "Erreur : SUPABASE_URL manquant ou vide dans $ENV_FILE." >&2
  exit 1
fi
if [[ -z "${CRON_SECRET:-}" ]]; then
  echo "Erreur : CRON_SECRET manquant ou vide dans $ENV_FILE — récupère-le depuis les secrets" >&2
  echo "de la Function send-reminders (dashboard Supabase → Edge Functions → Secrets)." >&2
  exit 1
fi

EMAIL="$1"
TYPE="${2:-match}"
RDV_ID="${3:-}"

QUERY="email=$(printf '%s' "$EMAIL" | jq -sRr @uri)&type=$(printf '%s' "$TYPE" | jq -sRr @uri)"
if [[ -n "$RDV_ID" ]]; then
  QUERY="$QUERY&rdvId=$(printf '%s' "$RDV_ID" | jq -sRr @uri)"
fi

curl -sS -X POST "$SUPABASE_URL/functions/v1/send-test-reminder?$QUERY" \
  -H "Authorization: Bearer $CRON_SECRET" | jq .

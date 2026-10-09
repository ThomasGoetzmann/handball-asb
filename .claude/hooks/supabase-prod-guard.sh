#!/usr/bin/env bash
# Hook PreToolUse (Bash) : demande une confirmation avant toute commande CLI qui écrit dans le Supabase de prod.
# Le projet lié (goasmohjtsicgrncjzvf) est la production, il n'y a pas d'environnement intermédiaire.
cmd=$(jq -r '.tool_input.command // empty')

if grep -qE 'supabase\s+(db\s+push|functions\s+deploy|secrets\s+(set|unset)|migration\s+repair)|--linked' <<<"$cmd"; then
  jq -n '{hookSpecificOutput: {
    hookEventName: "PreToolUse",
    permissionDecision: "ask",
    permissionDecisionReason: "Cette commande cible le Supabase de PRODUCTION."
  }}'
fi
exit 0

#!/usr/bin/env bash
# Lance l'app en pointant sur la base Supabase locale (wwwroot/appsettings.Development.json).
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
PROJECT="$REPO_ROOT/src/HandballAsb.Web/"

rm -rf "$PROJECT/bin" "$PROJECT/obj"
dotnet clean "$PROJECT"
dotnet build "$PROJECT"
dotnet run --project "$PROJECT" --launch-profile dev

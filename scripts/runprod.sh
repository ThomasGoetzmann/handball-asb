#!/usr/bin/env bash
# Lance l'app en pointant sur la base Supabase de prod (wwwroot/appsettings.json).
#
# WasmApplicationEnvironmentName=Production est indispensable : pour une app Blazor
# WebAssembly standalone, l'environnement (Development/Production) est figé au BUILD,
# pas au lancement — ASPNETCORE_ENVIRONMENT du launch profile ne suffit pas, sinon
# appsettings.Development.json reste chargé même en "prod".
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
PROJECT="$REPO_ROOT/src/HandballAsb.Web/"

rm -rf "$PROJECT/bin" "$PROJECT/obj"
dotnet clean "$PROJECT"
dotnet build "$PROJECT" -p:WasmApplicationEnvironmentName=Production
dotnet run --project "$PROJECT" --launch-profile prod -p:WasmApplicationEnvironmentName=Production

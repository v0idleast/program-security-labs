#!/usr/bin/env bash
# Starts the StudyForge backend (http://localhost:5080) and frontend (http://localhost:5173) together.
# Ctrl+C stops both. Works with the bash 3.2 that ships with macOS.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"

command -v dotnet >/dev/null || { echo "error: .NET SDK 10 is required (dotnet not found)" >&2; exit 1; }
command -v npm >/dev/null || { echo "error: Node.js 24+ is required (npm not found)" >&2; exit 1; }

if [ ! -d "$ROOT/frontend/node_modules" ]; then
  echo "==> Installing frontend dependencies"
  npm --prefix "$ROOT/frontend" ci
fi

# On exit (Ctrl+C, or one side crashing) stop every process this script started.
trap 'trap - EXIT INT TERM; echo; echo "==> Stopping"; kill 0 2>/dev/null' EXIT INT TERM

echo "==> Backend  http://localhost:5080  (Swagger: http://localhost:5080/swagger)"
dotnet run --project "$ROOT/backend/src/StudyForge.Api" --launch-profile http &
backend=$!

echo "==> Frontend http://localhost:5173"
npm --prefix "$ROOT/frontend" run dev &
frontend=$!

while kill -0 "$backend" 2>/dev/null && kill -0 "$frontend" 2>/dev/null; do
  sleep 1
done
echo "==> A process exited; shutting down the other one" >&2

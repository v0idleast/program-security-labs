#!/usr/bin/env bash
# Starts StudyForge with demonstration data: run-demo.sh [--reset]
# The data lives in demo-data/ with a database and an upload folder of its own. The normal database is never touched.
# --reset throws the demonstration data away and makes it again, e.g. just before a presentation.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
DATA="$ROOT/demo-data"

if [ "${1:-}" = "--reset" ]; then
  rm -rf "$DATA"
elif [ $# -gt 0 ]; then
  echo "usage: $0 [--reset]" >&2
  exit 2
fi

mkdir -p "$DATA"
export ConnectionStrings__Default="Data Source=$DATA/studyforge-demo.db"
export Storage__RootPath="$DATA/uploads"
export FileLog__Folder="$DATA/logs"
export Encryption__KeyFile="$DATA/master.key" # beside the data, because they are public; a real installation keeps it apart
export TwoFactor__RequiredForAdmins=false # the passwords below are public anyway, so a second factor would protect nothing
unset SeedAdmin__Email SeedAdmin__Password # the demonstration has an administrator of its own

if [ ! -f "$DATA/ready" ]; then
  echo "==> Creating demonstration data in $DATA"
  rm -f "$DATA"/studyforge-demo.db*
  dotnet run --project "$ROOT/backend/src/StudyForge.Api" --launch-profile http -- --seed-demo
  touch "$DATA/ready"
fi

cat <<'TEXT'
==> Demonstration accounts (password for all: demo-pass-42)
    student@demo.test   decks, a month of reviews, quizzes, a study group
    friend@demo.test    shares a deck with the group
    admin@demo.test     administration
TEXT
exec "$ROOT/scripts/run-dev.sh"

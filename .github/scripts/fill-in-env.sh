#!/usr/bin/env bash
# Makes a .env with new random passwords.
set -euo pipefail

while IFS= read -r line; do
  if [[ $line =~ ^[A-Z_]+=$ ]]; then
    line+=$(openssl rand -hex 24)
  fi
  echo "$line"
done < .env.example > .env

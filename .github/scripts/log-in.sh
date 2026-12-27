#!/usr/bin/env bash
# Prints an access token of the local tools.
set -euo pipefail
source .env

curl --fail --silent --show-error "$LOGIN_ADDRESS/realms/dutch-gov-rag/protocol/openid-connect/token" \
  -d grant_type=client_credentials -d client_id=local-tools -d "client_secret=$LOCAL_TOOLS_SECRET" | jq --raw-output .access_token

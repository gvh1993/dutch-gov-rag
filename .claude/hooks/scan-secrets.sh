#!/usr/bin/env bash
# Before an edit: blocks text that looks like a secret. It never shows the value.
# This knows a few patterns; it does not replace the scanner on the pull request.
set -uo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"
read_hook_input

# Without the text that an edit replaces: removing a secret must be possible.
new_text="$(sed -E 's/"old_string"[[:space:]]*:[[:space:]]*"([^"\\]|\\.)*"//g' <<< "$HOOK_INPUT")"

block_if_found() { # <description> <pattern>
  if grep -Eiq -- "$2" <<< "$new_text"; then
    block "Blocked: this text looks like it holds a secret ($1). Use a placeholder, an environment variable or user secrets."
  fi
}

block_if_found "password in a connection string" '(Password|Pwd)[[:space:]]*=[[:space:]]*[^;[:space:]\\"<{$%*]{4,}'
block_if_found "storage account key" 'AccountKey=[A-Za-z0-9+/=]{20,}'
block_if_found "private key" '-----BEGIN ([A-Z]+ )?PRIVATE KEY-----'
block_if_found "AWS access key" 'AKIA[0-9A-Z]{16}'
block_if_found "JWT" 'eyJ[A-Za-z0-9_-]{10,}\.eyJ[A-Za-z0-9_-]{10,}\.'
block_if_found "literal secret, key or token" '(client_?secret|api_?key|access_?token|secret_?key|auth_?token)[\\"'"'"']*[[:space:]]*[:=][[:space:]]*[\\"'"'"']+[A-Za-z0-9/+_.-]{20,}[\\"'"'"']'
exit 0

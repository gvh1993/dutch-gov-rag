#!/usr/bin/env bash
# Before an edit: blocks it while main is checked out.
set -uo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

if [[ "$(current_branch)" == "main" ]]; then
  block "Blocked: main is checked out. Make a branch first and work on that."
fi
exit 0

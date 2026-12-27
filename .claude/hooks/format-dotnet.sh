#!/usr/bin/env bash
# After an edit of a .cs file: fixes the whitespace in that file. Never blocks.
set -uo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"
read_hook_input

file="$(tool_argument file_path)"
[[ "$file" == *.cs && -f "$file" ]] || exit 0

cd "$CLAUDE_PROJECT_DIR" || exit 0
dotnet format whitespace . --folder --include "${file#"$CLAUDE_PROJECT_DIR"/}" >/dev/null 2>&1
exit 0

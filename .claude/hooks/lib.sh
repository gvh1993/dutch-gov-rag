#!/usr/bin/env bash
# Shared functions for the hooks. Loaded with 'source', not run on its own.
# A hook gets a JSON object on stdin, with the arguments of the tool call in tool_input.

read_hook_input() {
  HOOK_INPUT="$(cat)"
}

# Prints the text of tool_input.<name>, or nothing when it is missing.
# Without jq, which Git Bash does not have, sed is good enough for normal paths and commands.
# On Windows jq writes CRLF, hence the tr.
tool_argument() {
  local name="$1" json_text
  if command -v jq >/dev/null 2>&1 && [[ -z "${HOOKS_FORCE_SED:-}" ]]; then
    printf '%s' "$HOOK_INPUT" | jq -r --arg n "$name" '.tool_input[$n] // empty' 2>/dev/null | tr -d '\r'
  else
    json_text="$(sed -nE 's/.*"'"$name"'"[[:space:]]*:[[:space:]]*"(([^"\\]|\\.)*)".*/\1/p' <<< "$HOOK_INPUT" | head -n 1)"
    printf '%b' "${json_text//\\\"/\"}"   # %b replaces \n and \\
  fi
}

# Prints the name of the current branch, or nothing for a detached HEAD.
current_branch() {
  git -C "${CLAUDE_PROJECT_DIR:-$PWD}" symbolic-ref --quiet --short HEAD
}

# Stops the tool call. Only exit code 2 does that, and Claude reads the message.
block() {
  printf '%s\n' "$1" >&2
  exit 2
}

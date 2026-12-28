#!/usr/bin/env bash
# Before a shell command of the reviewer (.claude/agents/gh-reviewer.md): only allows commands that read.
# These are a few git commands, and reading an issue or its comments with gh api.
set -uo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"
read_hook_input

cmd="$(tool_argument command)"

if [[ "$cmd" == *$'\n'* || "$cmd" =~ [\;\&\|\<\>\`] || "$cmd" == *'$('* ]]; then
  block "Blocked for the reviewer: one command at a time, without pipes or redirections."
fi
if grep -Eq '[[:space:]](--output|--ext-diff|--textconv|--upload-pack|--exec|--receive-pack)([=[:space:]]|$)' <<< "$cmd"; then
  block "Blocked for the reviewer: this option can write a file or run a program."
fi

read_with_git='^git (diff|log|show|rev-parse|status)( |$)'
fetch='^git fetch origin( [A-Za-z0-9._/][A-Za-z0-9._/-]*)*$'
# A fixed path and no other options, because an option such as -X or -f makes gh api write.
issue='repos/(\{owner\}/\{repo\}|[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+)/issues/[0-9]+(/comments(\?per_page=[0-9]+)?)?'
read_issue="^gh api( --paginate)? (${issue}|'${issue}'|\"${issue}\")\$"

if [[ "$cmd" =~ $read_with_git || "$cmd" =~ $fetch || "$cmd" =~ $read_issue ]]; then
  exit 0
fi
block "Blocked for the reviewer: only git fetch origin, git diff, git log, git show, git rev-parse, git status, and reading an issue with gh api."

#!/usr/bin/env bash
# Before a shell command of the reviewer (.claude/agents/gh-reviewer.md): only allows commands that read.
# These are a few git commands, and reading an issue or its comments with gh api.
set -uo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"
read_hook_input

cmd="$(tool_argument command)"

read_with_git='^git (diff|log|show|rev-parse|status)( |$)'
fetch='^git fetch origin( [A-Za-z0-9._/][A-Za-z0-9._/-]*)*$'
# A fixed path and no other options, because an option such as -X or -f makes gh api write.
issue='repos/(\{owner\}/\{repo\}|[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+)/issues/[0-9]+(/comments(\?per_page=[0-9]+)?)?'
read_issue="^gh api( --paginate)? (${issue}|'${issue}'|\"${issue}\")\$"

if [[ "$cmd" =~ $fetch || "$cmd" =~ $read_issue ]]; then
  exit 0
fi
if [[ "$cmd" =~ $read_with_git ]]; then
  # No pipes, redirections or second command. And no quotes, backslashes, braces or *: the shell turns those into
  # another text than the one that is checked here.
  if [[ "$cmd" =~ [^A-Za-z0-9\ ._/:@~^=,+%#-] ]]; then
    block "Blocked for the reviewer: one git command at a time, without quotes, pipes or other special characters."
  fi
  # --output, --ext-diff and --textconv. Git also accepts them shortened, such as --outp.
  if [[ "$cmd" =~ \ --(ou|ext|textc) ]]; then
    block "Blocked for the reviewer: this option can write a file or run a program."
  fi
  exit 0
fi
block "Blocked for the reviewer: only git fetch origin, git diff, git log, git show, git rev-parse, git status, and reading an issue with gh api."

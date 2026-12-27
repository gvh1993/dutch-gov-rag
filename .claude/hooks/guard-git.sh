#!/usr/bin/env bash
# Before a shell command: blocks git commands that push to main, rewrite a remote branch or throw work away.
# This catches mistakes; it is not a lock. The real boundary is the branch protection on GitHub.
set -uo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"
read_hook_input

cmd="$(tool_argument command)"
[[ "$cmd" == *git* ]] || exit 0

# Reduce the ways to write a command to 'git <subcommand> <arguments>': more lines, quotes,
# redirections such as 2>&1, and general options such as -C <folder>.
# Quoted text with a space, such as a commit message, is not a command and becomes 'text'.
cmd="${cmd//$'\\\n'/ }"
cmd="${cmd//$'\n'/;}"
cmd="$(sed -E \
  -e 's/"([^"[:space:]]*)"/\1/g' \
  -e 's/"[^"]*"/text/g' \
  -e "s/'([^'[:space:]]*)'/\1/g" \
  -e "s/'[^']*'/text/g" \
  -e 's/[0-9]*>+(&[0-9]+|[[:space:]]*[^[:space:]|;&]+)//g' \
  -e 's/git([[:space:]]+(-[Cc][[:space:]]+[^[:space:]]+|--(git-dir|work-tree|namespace)[[:space:]]+[^[:space:]]+|-[^[:space:]]+))+/git/g' \
  <<< "$cmd")"

args='[^|;&]*'                 # the rest of the same command
end='([[:space:]|;&)]|$)'      # the end of a word

# Does the command run git with a subcommand and arguments that match this pattern?
runs_git() { grep -Eq "git[[:space:]]+$1" <<< "$cmd"; }

if runs_git "push${args}[[:space:]](-[a-zA-Z]*f|--force|--mirror|\+)"; then
  block "Blocked: no force push. Ask the user to do it if it is really needed."
fi
if runs_git "push${args}([[:space:]]--all${end}|[[:space:]:](refs/heads/)?main${end})"; then
  block "Blocked: no push to main. Push your own branch and open a pull request."
fi
if runs_git "push${args}[[:space:]](--delete|-d${end}|:[^[:space:]]+)"; then
  block "Blocked: only the user deletes remote branches."
fi
if runs_git "reset${args}[[:space:]]--hard" ||
  runs_git "clean${args}[[:space:]](-[a-zA-Z]*f|--force)" ||
  runs_git "(checkout|switch)${args}[[:space:]](-f|--force|--discard-changes)${end}" ||
  runs_git "checkout${args}[[:space:]]\./?${end}" ||
  runs_git "restore([[:space:]]+(--source=[^[:space:]]+|--))*[[:space:]]+\./?${end}" ||
  runs_git "restore${args}[[:space:]](--worktree|-W)${args}[[:space:]]\./?${end}" ||
  runs_git "stash[[:space:]]+(drop|clear)" ||
  runs_git "branch${args}[[:space:]](-[a-zA-Z]*[Df]|--force)"; then
  block "Blocked: this can throw away work for good. Ask the user to run it."
fi
# A push without a branch name pushes the branch that is checked out.
if runs_git "push" && [[ "$(current_branch)" == "main" ]]; then
  block "Blocked: no push while main is checked out. Switch to your own branch first, in a separate command."
fi
if runs_git "(switch|checkout)[[:space:]]+main${end}.*git[[:space:]]+push"; then
  block "Blocked: this switches to main and then pushes."
fi
exit 0

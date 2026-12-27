#!/usr/bin/env bash
# Before a shell command: blocks git commands that push to main, rewrite a remote branch or throw work away.
# This catches mistakes; it is not a lock. The real boundary is the branch protection on GitHub.
set -uo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"
read_hook_input

cmd="$(tool_argument command)"
[[ "$cmd" == *git* ]] || exit 0

# Reduce the ways to write a command to 'git <subcommand> <arguments>': lines that continue with \, quotes,
# redirections such as 2>&1, and general options such as -C <folder>.
cmd="${cmd//$'\\\n'/ }"
cmd="$(sed -E \
  -e "s/[\"']//g" \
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
  runs_git "checkout${args}[[:space:]]\.${end}" ||
  runs_git "restore([[:space:]]+(--worktree|-W|--))*[[:space:]]+\.${end}" ||
  runs_git "branch${args}[[:space:]](-[a-zA-Z]*[Df]|--force)"; then
  block "Blocked: this can throw away work for good. Ask the user to run it."
fi
# A push without a branch name, or with HEAD, pushes the current branch.
if [[ "$(current_branch)" == "main" ]] &&
  runs_git "push([[:space:]]+-[^[:space:]]+)*([[:space:]]+[^[:space:]|;&-][^[:space:]|;&]*)?([[:space:]]+HEAD)?[[:space:]]*([|;&)]|\$)"; then
  block "Blocked: main is checked out, so this pushes to main."
fi
exit 0

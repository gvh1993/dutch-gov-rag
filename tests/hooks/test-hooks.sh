#!/usr/bin/env bash
# Runs the hooks in .claude/hooks with example input, and checks that they block (exit 2) or allow (exit 0).
set -uo pipefail

repository="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
hooks="$repository/.claude/hooks"
CLAUDE_PROJECT_DIR="$(mktemp -d)"
export CLAUDE_PROJECT_DIR
trap 'rm -rf "$CLAUDE_PROJECT_DIR"' EXIT
git -C "$CLAUDE_PROJECT_DIR" init -q
git -C "$CLAUDE_PROJECT_DIR" -c user.name=test -c user.email=test@example.com commit -q --allow-empty -m init

failures=0

on_branch() { git -C "$CLAUDE_PROJECT_DIR" switch -q -C "$1"; }

# expect <exit code> <description> <json> <hook>
expect() {
  local expected="$1" description="$2" json="$3" hook="$4" actual
  # Not started with 'bash', just as Claude Code does it, so a file that cannot run fails here.
  "$hooks/$hook" <<< "$json" >/dev/null 2>&1
  actual=$?
  if [[ $actual -ne $expected ]]; then
    echo "FAILED: $hook gave exit $actual, not $expected: $description"
    failures=$((failures + 1))
  fi
}

# Puts a command in the JSON that a hook gets.
command_json() {
  local text="${1//\\/\\\\}"
  text="${text//\"/\\\"}"
  printf '{"tool_input":{"command":"%s"}}' "${text//$'\n'/\\n}"
}
blocks_command() { expect 2 "$1" "$(command_json "$1")" guard-git.sh; }
allows_command() { expect 0 "$1" "$(command_json "$1")" guard-git.sh; }

echo "guard-git.sh"
on_branch feature/12
while IFS= read -r cmd; do blocks_command "$cmd"; done <<'COMMANDS'
git push --force
git push -f origin feature/12
git push --force-with-lease
git -C . push --force
git -c core.pager=cat --no-pager push --force
git --git-dir .git push --force
git push origin +feature/12
git push --mirror
git push --all origin
git push origin main
git push origin main; echo done
git push origin "main"
git push origin main 2>&1 | tail -n 5
git push origin HEAD:main
git push origin HEAD:refs/heads/main
git -c a=b push origin main
git push origin --delete feature/12
git push origin :feature/12
git reset --hard
git reset -q --hard origin/main
git -C src reset --hard
git clean -fd
git clean -d --force
git checkout .
git checkout HEAD -- .
git restore .
git branch -D feature/12
git branch --delete --force feature/12
git checkout -f main
git checkout ./
git switch --discard-changes feature/13
git restore --source=HEAD .
git restore --staged --worktree .
git stash clear
git status && git push --force
git -C "/my folder" push --force
git commit -m "Add text" && git push origin "main" && echo "all done"
git switch main && git merge feature/12 && git push
COMMANDS
blocks_command $'git push \\\n  --force'
blocks_command $'git push origin main\necho done'
blocks_command $'git switch main\ngit push'
allows_command $'git commit -m "Add a guard\n\nIt blocks git push --force."'
while IFS= read -r cmd; do allows_command "$cmd"; done <<'COMMANDS'
git status
git push
git push -u origin feature/12
git push -u origin HEAD 2>&1
git push origin feature/main-menu
git push origin feature/fix-main
git push origin feature/12 && git switch main
git reset --soft HEAD~1
git clean -n
git checkout -b feature/13
git checkout -- src/Program.cs
git restore --staged .
git restore ./src/Program.cs
git branch -d feature/12
git commit -m "Explain why git push --force is blocked"
grep -rn 'git push origin main' docs
dotnet build
COMMANDS

on_branch main
while IFS= read -r cmd; do blocks_command "$cmd"; done <<'COMMANDS'
git push
git push -q
git push origin
git push -u origin HEAD
git push origin -u
git push origin @
git push 2>&1
git push; echo done
COMMANDS
allows_command "git pull"

echo "guard-branch.sh"
edit='{"tool_input":{"file_path":"src/Program.cs"}}'
on_branch main
expect 2 "edit on main" "$edit" guard-branch.sh
on_branch feature/12
expect 0 "edit on feature/12" "$edit" guard-branch.sh

echo "scan-secrets.sh"
# Written in parts, so that a scanner does not take these made-up values for real secrets.
expect 2 "connection string" '{"tool_input":{"content":"Host=db;Pass''word=madeup1"}}' scan-secrets.sh
expect 2 "AWS key" '{"tool_input":{"content":"AK''IAABCDEFGHIJKLMNOP"}}' scan-secrets.sh
expect 2 "private key" '{"tool_input":{"content":"-----BEGIN RSA PRI''VATE KEY-----"}}' scan-secrets.sh
expect 0 "placeholder" '{"tool_input":{"content":"Host=db;Password=<password>"}}' scan-secrets.sh
expect 0 "password that is not in the code" '{"tool_input":{"content":"var password = GetPassword(); options.Password = settings.Password;"}}' scan-secrets.sh
expect 0 "normal code" '{"tool_input":{"content":"var total = a + b;"}}' scan-secrets.sh
expect 0 "edit that removes a secret" '{"tool_input":{"old_string":"\"Host=db;Pass''word=madeup1\"","new_string":"settings"}}' scan-secrets.sh

echo "guard-review-bash.sh"
issue='gh api repos/{owner}/{repo}/issues/12'
while IFS= read -r cmd; do expect 0 "$cmd" "$(command_json "$cmd")" guard-review-bash.sh; done <<COMMANDS
git diff origin/main...origin/feature/12
git status
git fetch origin
git fetch origin feature/12
git log --oneline -n 20 origin/main..origin/feature/12
git show origin/feature/12:src/Program.cs
git diff --stat HEAD~2 -- src/DutchGovRag.Web
$issue
gh api --paginate "repos/{owner}/{repo}/issues/12/comments?per_page=100"
COMMANDS
while IFS= read -r cmd; do expect 2 "$cmd" "$(command_json "$cmd")" guard-review-bash.sh; done <<COMMANDS
git push
git -c core.pager=touch log
git diff --output=file.txt
git diff --outp=file.txt
git diff "--output=file.txt"
git log '--output=file.txt'
git diff --out\\put=file.txt
git diff {--output=file.txt,HEAD}
git diff --ext-diff
git show --textconv
git fetch --upload-pack=program origin
git log | sh
git status; rm file.txt
$issue -X DELETE
$issue/comments -f body=hello
gh api repos/{owner}/{repo}/pulls/12/merge
rm file.txt
COMMANDS
expect 2 "two lines" "$(command_json $'git log HEAD\nrm file.txt')" guard-review-bash.sh

echo "verify-dotnet.sh"
# A fake dotnet: 'build' fails when there is a file broken-build, 'test' when there is a file broken-<test project>.
fake_dotnet="$(mktemp -d)"
trap 'rm -rf "$CLAUDE_PROJECT_DIR" "$fake_dotnet"' EXIT
cat > "$fake_dotnet/dotnet" <<'DOTNET'
#!/usr/bin/env bash
part="build"
[[ "$1" != "test" ]] || part="${3##*.}"
[[ -f "broken-$part" ]] || exit 0
echo "Program.cs(1,1): error CS0001: made up"
exit 1
DOTNET
chmod +x "$fake_dotnet/dotnet"
PATH="$fake_dotnet:$PATH"
cd "$CLAUDE_PROJECT_DIR" || exit 1
git update-ref refs/remotes/origin/main HEAD

first='{"stop_hook_active":false}'
again='{"stop_hook_active":true}'
touch broken-build
expect 0 "same code as origin/main" "$first" verify-dotnet.sh
echo "class Program;" > Program.cs
expect 2 "broken build, new file" "$first" verify-dotnet.sh
git add Program.cs
git -c user.name=test -c user.email=test@example.com commit -q -m "Add program"
expect 2 "broken build, committed" "$first" verify-dotnet.sh
expect 2 "broken build, 2nd attempt" "$again" verify-dotnet.sh
expect 2 "broken build, 3rd attempt" "$again" verify-dotnet.sh
expect 0 "broken build, after the last attempt" "$again" verify-dotnet.sh
SKIP_DOTNET_VERIFY=1 expect 0 "switched off" "$first" verify-dotnet.sh
rm broken-build
touch broken-UnitTests
expect 2 "broken unit test" "$first" verify-dotnet.sh
rm broken-UnitTests
touch broken-ArchitectureTests
expect 2 "broken architecture test" "$first" verify-dotnet.sh
rm broken-ArchitectureTests
expect 0 "everything passes" "$first" verify-dotnet.sh
touch broken-build
expect 0 "same code as the last time that everything passed" "$first" verify-dotnet.sh
echo "class Other;" > Program.cs
expect 2 "changed again" "$first" verify-dotnet.sh

echo "settings.json and agents"
# A hook that does not exist does not block anything, and nobody would notice.
while IFS= read -r hook; do
  if [[ ! -x "$hooks/$hook" ]]; then
    echo "FAILED: $hook is in use, but cannot run"
    failures=$((failures + 1))
  fi
done < <(grep -oh '[a-z-]*\.sh' "$repository/.claude/settings.json" "$repository"/.claude/agents/*.md)

if [[ $failures -gt 0 ]]; then
  echo "$failures check(s) failed."
  exit 1
fi
echo "All checks passed."

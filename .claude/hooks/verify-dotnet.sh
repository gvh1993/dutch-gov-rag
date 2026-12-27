#!/usr/bin/env bash
# When Claude wants to stop: sends it back while the build, the unit tests or the architecture tests fail.
# Does nothing when the code is the same as on origin/main, or as the last time that everything passed.
# To switch it off, start Claude Code with SKIP_DOTNET_VERIFY=1.
set -uo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"
read_hook_input

max_attempts=3

[[ -z "${SKIP_DOTNET_VERIFY:-}" ]] || exit 0
command -v dotnet >/dev/null 2>&1 || exit 0
cd "$CLAUDE_PROJECT_DIR" || exit 0

state="$(git rev-parse --git-dir)/verify-dotnet"
mkdir -p "$state"

code=('*.cs' '*.razor' '*.csproj' '*.props' '*.slnx' '.editorconfig' 'global.json' 'evals/*.json')

new_files() {
  git ls-files --others --exclude-standard -- "${code[@]}"
}

# One hash for the commit plus every change that is not committed yet.
code_version() {
  {
    git rev-parse HEAD
    git diff HEAD --binary -- "${code[@]}"
    new_files
    new_files | git hash-object --stdin-paths
  } | git hash-object --stdin
}

if git diff --quiet origin/main -- "${code[@]}" && [[ -z "$(new_files)" ]]; then
  exit 0
fi

version="$(code_version)"
if [[ "$version" == "$(cat "$state/passed" 2>/dev/null)" ]]; then
  exit 0
fi

# stop_hook_active is true when this hook already sent Claude back in this turn.
grep -Eq '"stop_hook_active"[[:space:]]*:[[:space:]]*true' <<< "$HOOK_INPUT" || rm -f "$state/attempts"

log="$state/log"
if dotnet build DutchGovRag.slnx --nologo -v quiet -tl:off > "$log" 2>&1 &&
  dotnet test --project tests/DutchGovRag.UnitTests --no-build > "$log" 2>&1 &&
  dotnet test --project tests/DutchGovRag.ArchitectureTests --no-build > "$log" 2>&1; then
  echo "$version" > "$state/passed"
  exit 0
fi

echo attempt >> "$state/attempts"
if (( $(wc -l < "$state/attempts") > max_attempts )); then
  rm -f "$state/attempts"
  echo '{"systemMessage": "verify-dotnet: the build or a test still fails. Claude stopped trying."}'
  exit 0
fi

errors="$(grep -E 'error|failed' "$log" | sort -u | head -n 30)"
block "The build or a test fails, so you are not done. Fix it, or say clearly why you cannot.

${errors:-$(tail -n 30 "$log")}"

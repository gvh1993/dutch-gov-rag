#!/usr/bin/env bash
# Prints what search finds for every question of the evals. The same results give the same score.
set -euo pipefail

token=$(.github/scripts/log-in.sh)
jq --raw-output '.questions[].question' evals/DutchGovRag.Evals/questions.json | while IFS= read -r question; do
  echo "$question"
  curl --fail --silent --show-error --get http://localhost:5080/search \
    --data-urlencode "question=$question" --data limit=5 --header "Authorization: Bearer $token" | jq --raw-output '.results[] | "  " + .citation'
done

#!/usr/bin/env bash
# Prints the five articles that the model would get for every question of the evals, in alphabetical order. Not in the
# order of search: another processor gives a slightly different embedding, so two articles that are almost as close can
# change places.
set -euo pipefail

token=$(.github/scripts/log-in.sh)
jq --raw-output '.questions[].question' evals/DutchGovRag.Evals/questions.json | while IFS= read -r question; do
  echo "$question"
  curl --fail --silent --show-error --get http://localhost:5080/search \
    --data-urlencode "question=$question" --data limit=5 --header "Authorization: Bearer $token" | jq --raw-output '[.results[].citation] | sort[] | "  " + .'
done

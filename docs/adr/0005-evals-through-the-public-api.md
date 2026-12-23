# 5. Evals with a fixed question set, through the public API

- **Status:** Accepted
- **Date:** 2026-12-22

## Context

So far, choices such as the embedding model rest on a handful of questions. To know whether a change helps, we need the same measurement before and after it. Models and search will change, and may later be replaced by a cloud service, so the measurement should not depend on them.

## Decision

- Twenty fixed questions in [questions.json](../../evals/DutchGovRag.Evals/questions.json), each with the expected answer and the articles that it needs. Three have no answer in the imported laws, because "I do not know" is then the right reply.
- The questions use the words of a citizen. They were written from the text of the laws, before looking at what search finds, so they are not chosen to look good or bad.
- The evals are a console application that only uses the HTTP API. It works for any version of the assistant that has the same API.
- Search is measured on its own, without a language model: are all needed articles in the first five results, the number that the language model gets? This is fast, and gives the same score on every run.
- The report is a Markdown file in the repository, so a pull request shows how the scores change.

## Consequences

- The baseline finds everything needed for 14 of 17 questions ([results](../evals/retrieval.md)). The three misses are not in the first 20 results either, so giving the model a few more chunks does not help.
- In these misses, the law uses other words than the citizen: information is not "refused" but its disclosure "remains withheld" ("blijft achterwege"). A quick try with the Dutch full-text search of PostgreSQL ranked these articles 16th, 58th and 103rd. So hybrid search, the fix that [ADR 3](0003-local-embeddings-with-bge-m3.md) suggests, may not solve them. Test it next to alternatives, such as rewriting the question in legal terms first. [ADR 7](0007-no-hybrid-search.md) has the results.
- Twenty questions show large differences, not small ones: one question is 5 to 6 percentage points.
- Tuning on these questions makes the score less honest over time. Add new questions regularly, preferably from real users.
- The laws change. The report names the versions, and a weekly test checks that the needed articles still exist. The expected answers avoid amounts that change every year.

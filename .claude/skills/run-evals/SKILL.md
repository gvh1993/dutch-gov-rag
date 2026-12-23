---
name: run-evals
description: Run the evals of this repository and compare the scores with main. Use after a change to chunking, embeddings, search, the answer prompt or a model, or when asked whether a change makes the assistant better.
---

# Run the evals and compare the scores

The [README](../../../README.md#evals) explains what the evals measure, and [ADR 5](../../../docs/adr/0005-evals-through-the-public-api.md) and [ADR 6](../../../docs/adr/0006-a-judge-that-checks-points.md) why they work this way.

## 1. Choose what to measure

| Changed | Run | Time on 4 CPU cores |
| --- | --- | --- |
| Chunking, embeddings or search | `retrieval`, then `answers` | 4 minutes, then 16 minutes |
| Answer prompt or answer model | `answers` | 16 minutes |
| Judge prompt or judge model | `judge`, then `answers` | 6 minutes, then 16 minutes |

Start with `retrieval` when search changed. If that score drops, stop and report it before spending time on `answers`.

## 2. Prepare

1. Start the assistant with the changed code, as described in the README. Restart it if it was already running with older code.
2. Check that it is ready: `curl http://localhost:5080/health/ready`.
3. The database may only contain the laws in `questions.json`; other laws influence the result. If there are others, ask the user before removing anything: the database is in a Docker volume that they may use.
4. For `answers` and `judge`, the judge model must be in Ollama; see the README.

## 3. Run

```bash
dotnet run --project evals/DutchGovRag.Evals -- <retrieval|answers|judge>
```

Run it in the background, because it takes minutes. It overwrites its report in `docs/evals`.

## 4. Compare with main

```bash
git fetch origin main
git diff origin/main -- docs/evals
```

- Check the version of the laws and the judge first. If they differ from main, the scores are not comparable: also run the evals on main, or say so.
- List every question that changed, in both directions. A higher total can hide a question that got worse.
- One question more or less can be a mistake of the judge ([how often](../../../docs/evals/judge.md)). Read the answers that changed grade, and say so when you disagree with the judge.

## 5. Report

Give the score before and after, the questions that changed with the reason, and your conclusion: better, worse, or no clear difference. Update the scores in the README when they change, and commit the new reports with the change, so the pull request shows both.

## Do not

- Change questions, expected points, needed articles or checks by hand to improve a score. If one is wrong, fix it in a separate pull request and explain why.
- Put questions or answers from the evals in a prompt.

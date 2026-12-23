# 6. A local judge that checks points, not answers

- **Status:** Accepted
- **Date:** 2026-12-23

## Context

[ADR 5](0005-evals-through-the-public-api.md) measures search. We also need to know whether the answers are right. Reading twenty answers by hand after every change takes too long, and a comparison of words fails on answers that say the same thing differently. A language model can judge, but it makes mistakes too, and a small local model makes more of them.

Microsoft.Extensions.AI.Evaluation has ready-made evaluators. Its documentation warns that their prompts "can be especially poor when a smaller / local model is used", and they were tuned for GPT-4o.

## Decision

- Every question lists the points that a good answer contains, the core first. The judge only checks, for each point, whether the answer contains it, and must first quote the words that show it.
- Code turns the checks into a grade: without the core an answer is wrong, with every point it is correct, and otherwise it is partly correct.
- No judge is needed when the assistant says that it does not know. That is correct when the laws do not answer the question, and wrong otherwise.
- The judge is Qwen 3.5 (9B), about 6.6 GB, through Ollama. It is larger than the model that answers, and from another maker, because models tend to prefer their own style. It is used through `IChatClient`, so it can be replaced.
- We measure the judge as well. [judge-calibration.json](../../evals/DutchGovRag.Evals/judge-calibration.json) has sixteen real answers that were checked one by one, called "by hand" below. Run this measurement again after a change of judge or prompt.

## Why not ask for a grade?

We tried that first, on the same sixteen answers:

| What the judge is asked | Same grade as by hand |
| --- | --- |
| Explain, then grade the whole answer | 10 of 16 |
| List what is missing or contradicted, then say whether it answers the question | 9 of 16 |
| Check each expected point, with a quote | 15 of 16 |

The first judge explained that an answer was about "fundamentally different" subjects, and still called it partly right. The second mostly returned empty lists. For the third, the checks by hand were made again per point, so the rows are not an exact comparison.

## Consequences

- The first score is 12 of 20 correct, 4 partly correct and 4 wrong. By hand it is 11 of 20: the judge missed that one answer leaves out a signature.
- Better search alone is not enough. For five of the eight questions without a correct answer, search did find the right article, but the answer was incomplete, wrong or missing. So the prompt and the model that answers deserve as much attention.
- The [judge](../evals/judge.md) agrees with 30 of 32 checks by hand. One wrong check can change a grade, so read the [answers](../evals/answers.md) before drawing conclusions from a difference of one or two questions.
- The prompt was improved on the same answers that measure it, so the real reliability is probably somewhat lower. New answers must be added to find out.
- The checks by hand were made by Claude, a larger AI model, while building this. No lawyer or other person has reviewed them yet.
- The judge only looks for expected points. It does not notice a wrong claim that is added to a complete answer, and it does not check whether the cited source supports the claim.
- A run takes about 16 minutes on four CPU cores, too slow for every pull request.

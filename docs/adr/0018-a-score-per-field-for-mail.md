# 18. A score per field for reading mail, without a judge

- **Status:** Accepted
- **Date:** 2026-12-26

## Context

Reading a Woo request only proposes words that are really in the mail ([ADR 15](0015-only-words-of-the-mail-in-a-proposal.md)). They can still be the wrong words: the date of the mail as the period, or the name of a neighbour as the applicant. Three sample mails do not tell how often that happens.

One score for the whole mail is not enough either. To improve the prompt or choose a model, we need to know which field goes wrong, and how.

## Decision

- Twenty-five made-up mails in [mails.json](../../evals/DutchGovRag.Evals/mails.json), with what a careful employee would record: sixteen Woo requests and nine other mails. Most have one difficulty, such as no name, a period without an end, or an instruction for the model. They were written before looking at what a model makes of them.
- Code compares the values, without a language model as judge. That is possible because a value is always a piece of the mail.
- A piece can start or end a little earlier or later and still be right: "offertes" or "de offertes van de aannemers". So the expected value has two parts: the words that must be in it (`core`), and the longest piece that is still right (`within`). Words that change the meaning belong to the first part, such as "vanaf" in "vanaf 1 september 2024".
- A field is right, missing or wrong. A wrong value counts as worse than a missing one, because it looks right to the employee. A field that must stay empty counts as well: a made-up applicant is a mistake.
- Requested items are counted one by one: missed, and extra. Two documents in one item count as not separated, because the prompt asks for each subject apart.
- When a request is not recognised as one, its fields count as not read. An empty field is then never right by accident.
- The kinds are reported in both directions. A missed request is the worse mistake, because the legal deadline starts anyway.
- Like the other evals, it only uses the HTTP API ([ADR 5](0005-evals-through-the-public-api.md)).

## Why not something else?

- **A language model as judge** makes mistakes itself ([ADR 6](0006-a-judge-that-checks-points.md)), and some mails have an instruction that it could follow.
- **Compare the exact text.** Then "de offertes" is wrong when we expected "offertes", and the score measures articles instead of understanding.
- **Count the words that are the same** (such as an F1 score per token). That gives partial points, but 0.7 does not tell an employee whether the value can be used.
- **Real mail** is more varied, but contains personal data.

## Consequences

- A test runs all expected values through the real checks of the domain, so a perfect model can get a perfect score.
- Sixteen requests show large differences, not small ones: one is about 6 percentage points.
- Claude wrote the mails and the expected values. Real mail is messier, and an employee may judge a border case differently. Corrections of employees can become new cases later.
- Tuning the prompt on these mails makes the score less honest over time. Do not copy them into the prompt.
- The first score of Gemma 4 (E2B) is 16 of 25 mails with nothing to correct ([report](../evals/mail.md)). It missed three requests, and took three other mails for a request.
- Three mails have an instruction for the model, and it followed all three: one changed the period and added an item (but not the applicant, as it asked), one hid a request, and one turned a complaint into a request. The rule of ADR 15 does not stop this, because the words are really in the mail. Three mails are a first look, not a replacement for the attacks of [ADR 12](0012-prompt-injection-measured-with-bait.md).

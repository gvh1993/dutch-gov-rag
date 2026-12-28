# 23. Search in questions that a model wrote for every text

- **Status:** Accepted
- **Date:** 2026-12-28

## Context

A law uses other words than the people who ask about it. Someone asks "Mag ik mijn bezwaar mondeling toelichten?" (may I explain my objection in person?), and the law says that interested parties "worden gehoord" (are heard). Search compares the meaning of both, and still puts that article in place 33. The model only gets the first five, so it cannot answer.

With a larger model, all three wrong answers in the [evals](../evals/README.md#a-larger-model) were questions for which search missed the article. An earlier experiment ([pull request 12](https://github.com/gvh1993/dutch-gov-rag/pull/12)) showed that keyword search next to vector search makes it worse, because the words are the problem.

## Decision

- A language model writes five questions in plain language for every chunk, that a person without legal knowledge could ask and that the chunk answers. Each question gets an embedding.
- The score of a chunk is the average of two similarities with the question of the user: that of its text, and that of its closest written question.
- **The written questions only count when every text that the reader may see has them.** Questions resemble each other more than they resemble a law, so a text without them drops far down: with questions for only the Awb, article 5.1 of the Woo went from place 32 to 192. Until all are written, search works as before.
- An import does not wait for the model. A background service of the API writes the questions afterwards. A text that stays the same in a new import keeps them.
- It is off by default. It takes hours without a GPU, and the small default model does not write them well enough.
- Only search uses the questions. They are never shown, are no source for an answer, and the answer model does not see them. So there is still no answer without a citation of a real text ([ADR 4](0004-only-answers-with-valid-citations.md)).

## What was measured

Whether a needed article is in the first five results, for the 17 questions of the evals and for 38 other questions that Claude wrote before any question was generated:

| Search | Evals (17) | Other questions (38) |
| --- | --- | --- |
| Text only (before) | 14 | 29 |
| Only the written questions | 11 | 31 |
| Best of text and written question | 11 | 31 |
| Text and questions together in one embedding | 15 | 32 |
| **Average of the text and its closest question** | **14** | **34** |
| The same, with questions of the small Gemma 4 (E2B) | 14 | 31 |

The questions of the first five rows are of Gemma 4 (31B). This was an experiment outside the application, with the same texts, models and instructions.

RESULT_PLACEHOLDER

## Why not something else?

- **Rewrite the question of the user** in legal terms. Pull request 12 measured it with the small model: worse, and it makes every question slower. This way the slow work is done once.
- **Add the abbreviation "Woo" to every chunk,** because the law never uses it. Without the written questions it changed nothing. With them it found two more of the 55, which can be chance.
- **Correct the scores of texts without questions,** instead of ignoring all questions until they are complete. That needs a number that depends on the models and the laws, and nobody would notice when it is wrong.
- **Give the answer model ten chunks instead of five.** It would find more, but doubles the time of an answer on a CPU. It can still be added.

## Consequences

- The gain is for questions in plain language. It costs something too: "Mag ik een Woo-verzoek ook telefonisch doen?" (may I make a request by phone?) dropped from place 5 to 10.
- "Wanneer mag een Woo-verzoek geweigerd worden?" (when may a request be refused?) is not solved. Its article comes closer, but in place 10 or 38 depending on how the model words its questions.
- Writing the questions for the Woo and the Awb takes about 40 minutes on an RTX 5090. Answers are slower in that time, because they share the model.
- One new text turns the questions off for everyone who may read it, until its questions are written. When the model never replies with questions for a text, that stays so. The log has a warning.
- Turning the setting off stops the writing, but search keeps using questions that are complete. Another chat model does not write them again.
- The instructions tell the model to help with a law, also for an internal document. How good its questions for those are, is not measured.
- Several ways to combine the scores were tried on the same questions, so the chosen one can look a little better than it is.

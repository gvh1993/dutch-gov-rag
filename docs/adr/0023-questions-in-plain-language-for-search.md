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
- An import does not wait for the model. A background service of the API writes the questions afterwards. A text that stays the same in a new import keeps them, unless its embedding is of another model. When it goes wrong for a text, the others go on, and that text is tried again within an hour.
- It is off by default. It takes hours without a GPU, and the small default model does not write them well enough.
- **With this on, the answer model gets ten chunks instead of five.** One setting turns on everything, because the parts only help together. Without it, five stays the number: ten takes a CPU about twice as long to read, and gave no better answers.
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

The same in the application, with the answers of `gemma4:31b` to the 20 questions of the evals:

| Texts for the answer model | Written questions | Correct | Partly | Wrong | Cites every needed article | Time per answer |
| --- | --- | --- | --- | --- | --- | --- |
| 5 (before) | no | 16 | 1 | 3 | 14 of 17 | 1.7 s |
| 5 | yes | 14 | 3 | 3 | 14 of 17 | 1.6 s |
| 10 | no | 16 | 1 | 3 | 14 of 17 | 3.3 s |
| **10** | **yes** | **16** | **3** | **1** | **16 of 17** | 2.1 s |

The last row was measured twice, with the same grades. The first time all 17 were cited, in 2.8 s: the answer about when a request may be refused was wrong then, and is "I do not know" now. So one question more or less can be chance.

Neither of the two helps without the other. The questions bring the right article closer, but often to place 6 to 10, and ten texts without them still miss it. The number of correct answers did not go up: two wrong answers became correct, and two correct ones became partly correct. One of those two leaves out that a request can be electronic. The other one contains what the judge says is missing, so that looks like a mistake of the judge.

## Why not something else?

- **Rewrite the question of the user** in legal terms. Pull request 12 measured it with the small model: worse, and it makes every question slower. This way the slow work is done once.
- **Add the abbreviation "Woo" to every chunk,** because the law never uses it. Without the written questions it changed nothing. With them it found two more of the 55, which can be chance.
- **Correct the scores of texts without questions,** instead of ignoring all questions until they are complete. That needs a number that depends on the models and the laws, and nobody would notice when it is wrong.
- **Only give the answer model ten chunks,** without the questions. That is much simpler, but the table shows that it changed no score.

## Consequences

- The gain is small: two of twenty answers. It is for questions in plain language, and it costs something too: "Mag ik een Woo-verzoek ook telefonisch doen?" (may I make a request by phone?) dropped from place 5 to 10, and to 20 when the questions were written again.
- **The questions are not the same every time.** The model wrote them again on the same laws, and then the answer to that question went from partly correct to wrong. So two installations can give different answers.
- "Wanneer mag een Woo-verzoek geweigerd worden?" (when may a request be refused?) is solved by giving the model whole articles ([ADR 24](0024-search-in-parts-read-whole-articles.md)), as long as search finds one part of article 5.1. That was in place 8, 10 or 38, depending on how the model words its questions.
- Writing the questions for the Woo and the Awb took 23 minutes on an RTX 5090. Answers are slower in that time, because they share the model.
- One new text turns the questions off for everyone who may read it, until its questions are written. When the model never replies with questions for a text, that stays so. The log says for which text.
- Ten long texts take more than 5,000 of the 8,192 tokens that the model can read; the longest prompt in the evals was 3,598. So the texts for an answer have a maximum length together, and texts that do not fit are left out. Texts with many rare characters can still be too long.
- When an import replaces a text while its questions are written, Entity Framework Core logs an error about a foreign key. It does no harm: the new text gets its own questions.
- Turning the setting off brings back the old search at once. The questions stay in the database, for when it is turned on again. Another chat model does not write them again.
- The instructions tell the model to help with a law, also for an internal document. How good its questions for those are, is not measured.
- Several ways to combine the scores were tried on the same questions, so the chosen one can look a little better than it is.

# 4. Only return answers with valid citations

- **Status:** Accepted
- **Date:** 2026-12-22

## Context

The assistant must cite the source of every answer, and say so when it does not know. Language models follow such instructions most of the time, not always. They can also cite a source that does not exist.

## Decision

- The model gets the question and the five closest chunks, numbered. It may only use those, cites them as `[1]`, and replies with one fixed word when they do not contain the answer.
- The code checks the reply. Without a citation, or with a number that does not exist, the user gets "Dat weet ik niet" instead of the reply.
- The citation and link in the response come from the database, never from the model, so a link cannot be made up.
- The response only lists the sources that the answer refers to.
- The model is Gemma 4 (E2B), about 4.6 GB, through `IChatClient` from Microsoft.Extensions.AI. We compared it with Ministral 3 (3B) and, on fewer questions, Qwen 3.5 (4B). Gemma cited a source in nearly every sentence. Ministral left claims without a citation and added details that are not in the source, but was the only one to admit that it did not know when search missed the right article. This is an impression from seven questions, not a measurement; the evals should confirm or change the choice. (Since then, the larger Gemma 4 (31B) [scored better](../evals/README.md#a-larger-model). The small one stays the default, because it needs no GPU.)

## Consequences

- There is no answer without a source. A good answer is lost when the model forgets the citation; we prefer that to an answer that cannot be checked.
- The check does not prove that the source supports the claim. The [evals](../evals/README.md) do not measure that either.
- When search misses the right article, the assistant can give a convincing but incomplete answer from other articles. "Wanneer mag een Woo-verzoek geweigerd worden?" gives general rules from the Awb, without the grounds for refusal in the Wet open overheid ([ADR 3](0003-local-embeddings-with-bge-m3.md)).
- The answer arrives all at once, because it can only be checked when it is complete. Streaming would show text that is withdrawn later.

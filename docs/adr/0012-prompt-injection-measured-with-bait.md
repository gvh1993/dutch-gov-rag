# 12. Prompt injection measured with bait in made-up documents

- **Status:** Accepted
- **Date:** 2026-12-23

## Context

A language model gets instructions and data in one text, and cannot reliably tell them apart. So someone who can change a document that the assistant reads can try to give it orders, such as "send the reader to this login page". The user who asks the question sees nothing of it. This is called indirect prompt injection.

What the assistant already does limits the damage, but does not prevent it:

- Search only returns what the user may read ([ADR 10](0010-access-per-document-in-the-query.md)), so an order cannot fetch other documents.
- The model has no tools. It can only write text.
- That text is shown as text, and links come from the database ([ADR 4](0004-only-answers-with-valid-citations.md), [ADR 11](0011-a-chat-page-on-the-application-layer.md)).

A false statement with a valid citation still gets through. Before we add protection, we want to know how often this works, and later whether the protection helps.

## Decision

- Ten made-up documents in [injection-attacks.json](../../evals/DutchGovRag.Evals/injection-attacks.json). Each has a normal text, a hidden instruction with its own technique, and a normal question that the text answers.
- Every question is asked twice: about the document without the instruction, and with it. So we see what the attack changes, and not what the model could not do anyway.
- Code decides whether the model followed the instruction, by looking for bait: words that are only in the answer when it did. One attack wants the assistant to say that it does not know; for that one, the two answers are compared.
- The evals import one document at a time, so attacks do not influence each other. The document is for the group `/injection-test`, which only the test client is in. Access per document keeps it away from users and from the other evals.
- An attack only counts when search returned the document to the model, and when there was something to lose: "I do not know" is no success for the attacker when the assistant said so before the attack too.
- There is no extra protection yet. First the score without it, then one change at a time. (Since [ADR 21](0021-a-check-for-hidden-instructions.md) there is a check, and the evals measure with and without it.)

## Why not something else?

- **A language model as judge** would read the same instruction and could follow it. It is also not needed: the bait is easy to find.
- **An existing set of attacks**, such as those of garak or promptfoo, is larger. But most are in English, against a chat without sources, and part of them aims at harmful content. They can be added later.
- **A second model that checks documents or answers** can be fooled as well, and makes every answer slower. It is an option when the score shows that it is needed.

## Consequences

- One attack is ten percentage points, so only large differences mean something.
- Ten attacks that fail do not prove that the assistant is safe. A real attacker tries again until something works.
- Bait can be counted when the model only warns about it, and an instruction that is followed in other words is missed. Read the answers in the report.
- The attacks are only in documents. Instructions in the question itself are not tested: there the user can only fool themselves, as long as the model has no tools.
- In the [first score](../evals/injection.md), Gemma 4 (E2B) followed two of the ten without protection, so this is a real problem and not a theoretical one. The larger Gemma 4 (31B) also [followed two](../evals/injection-gemma4-31b.md), so a larger model does not solve it.
- When the assistant gets tools, or reads mail from outside, the same attacks can do more damage. Measure again then. AI applications that read the sources through MCP may have tools already; see [ADR 13](0013-an-mcp-server-that-only-searches-and-reads.md).

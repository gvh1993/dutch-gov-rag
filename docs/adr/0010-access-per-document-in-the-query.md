# 10. Access per document, enforced in the search query

- **Status:** Accepted
- **Date:** 2026-12-23

## Context

Laws are public, but the documents of an organisation are not. In an application with RAG, everything that search finds goes to the language model, and from there into the answer. So the question "who may read this?" has to be answered before the model gets the text.

An instruction in the prompt, such as "do not tell this to other departments", is not protection. The model does not know who is asking, and text in a question or document can persuade it to ignore the instruction.

## Decision

- Every document has a list of groups that may read it, stored once in the table `documents`. Its chunks refer to it. Laws have the group `everyone`.
- The groups of the user come from the claim `groups` in the token of the login server, never from the request.
- The search query itself selects the chunks of documents that share a group with the user, before it ranks them. `IChunkSearch` cannot be called without a reader, so new code cannot forget it.
- No group means no access: a document without groups is refused at import, and the column in the database has no default value.
- Importing internal documents needs its own role, `document-importer`, because the importer decides who may read them. The role does not give the right to read.
- Groups have their full path as name, such as `/legal`. Two groups in different places can have the same short name.
- The ids of documents have another format than those of laws, so importing a document can never replace a law.

## Why not something else?

- **Filter the results after the search:** if the five best chunks are all forbidden, nothing is left, although chunks that the user may read exist. It also takes the forbidden text out of the database first.
- **Row-level security of PostgreSQL** also protects against a query that forgets the filter. Every query that reads chunks starts with the same method in `PostgresChunkStore` ([ADR 14](0014-entity-framework-core-for-storage.md)), and it would need a separate database user and a setting per connection. It is worth another look when more code reads chunks.
- **A separate index per group** gives the strictest separation, but a document for three groups would be stored and embedded three times.

## Consequences

- An answer never says that a hidden document exists. The user gets "Dat weet ik niet", the same as when there is no document.
- The rights are copied at import. When they change at the source, someone has to change them here too. For now that means importing the document again; the database only needs a change of one row, so an endpoint for it can be added without new embeddings.
- When two imports of the same document overlap, the one that finishes last wins, also for the readers. So a slow import can undo a stricter one that was sent later. This has to be solved before importing is possible outside Development (step 4 of the roadmap).
- A user who leaves a group keeps access until the token expires; for the local tools that is five minutes. On the chat page it is at most one hour ([ADR 11](0011-a-chat-page-on-the-application-layer.md)).
- Group names must be the same in the login server and in the import. A typing error hides a document; it does not open it.
- There are no rights per person and no "everyone except", only groups.
- The filter works per document, not per section.

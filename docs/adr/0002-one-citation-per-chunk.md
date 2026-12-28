# 2. Split laws per article, one citation per chunk

- **Status:** Accepted
- **Date:** 2026-12-22

## Context

Every answer must name its source. A common approach is to split text into windows of a fixed size with some overlap, but such a chunk can start halfway one article and end in the next, so it is unclear what to cite.

Laws already have a structure that lawyers refer to: "Artikel 3:4". Articles are usually short; in the laws we tried, the great majority fits in one chunk.

## Decision

- An article is the unit of a chunk. Short articles are not combined.
- An article longer than 2,000 characters (roughly 500 tokens) is split between paragraphs or list items. A single longer paragraph would stay whole.
- Every chunk starts with the law, the article and the headings above it, because an article rarely repeats what it is about.
- Text that is repealed or not in force yet is left out when reading the source.

## Consequences

- Each chunk has exactly one citation and one link.
- Very short articles give small chunks, which may rank poorly in vector search. The evals will show whether that matters.
- When a list is split, the later chunk lacks the sentence that introduces the list. For an answer, the model gets the whole article instead ([ADR 24](0024-search-in-parts-read-whole-articles.md)).
- The size is an estimate, but far below the limit of the embedding model ([ADR 3](0003-local-embeddings-with-bge-m3.md)).

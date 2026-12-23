# 7. No hybrid search for now

- **Status:** Accepted
- **Date:** 2026-12-23

## Context

Search finds every needed article for 14 of 17 questions ([results](../evals/retrieval.md)). In the three misses the law uses other words than the citizen: a request is not "refused", but disclosure "remains withheld" ("blijft achterwege"). [ADR 3](0003-local-embeddings-with-bge-m3.md) suggested hybrid search as a possible fix, and [ADR 5](0005-evals-through-the-public-api.md) doubted it.

So we tried the usual ways to improve search before building one of them. All were measured on the same 17 questions and the same laws, the Woo and the Awb:

| Search | All needed articles in the first 5 | Mean reciprocal rank |
| --- | --- | --- |
| **Embedding of the whole article (now)** | **14 of 17** | 0.65 |
| Dutch full-text search of PostgreSQL | 8 of 17 | 0.31 |
| Hybrid: embedding and full-text | 10 of 17 | 0.58 |
| Question rewritten in legal terms by Gemma 4 (E2B) | 12 of 17 | 0.60 |
| Original and rewritten question | 13 of 17 | 0.71 |
| Embedding per paragraph of an article | 13 of 17 | 0.69 |
| Embedding per article and per paragraph | 14 of 17 | 0.73 |

Combined rankings use reciprocal rank fusion with equal weights.

## Decision

Keep the search as it is. None of these finds one of the three missing articles in the first five results, and most lose articles that are found now.

## Why they do not help

- **Full-text search** needs shared words, and different words are the problem. Common words such as "bezwaar" and "besluit" occur in many articles, so it probably adds more noise than signal.
- **Rewriting** depends on a model that knows the legal terms. The small model changed the subject: a Woo request became a request to see personal data. It also adds about 7 seconds to every question on four CPU cores.
- **Smaller chunks** put the right article higher when it was already found, which does not matter for an answer that gets five chunks anyway.

## Consequences

- There is no extra code, index or waiting time that does not pay off.
- The next idea to test works the other way around: let a model write a few questions in plain language for every article at import, and search in those as well. In a small trial the three missing articles went to positions 7, 1 and 8. That trial is too kind: each article only competed with about 15 others, instead of all 611 chunks.
- That idea takes about 15 seconds per chunk on four CPU cores, so more than two hours for these two laws. It needs a GPU to measure, so it is built as an option that is off by default (`WriteQuestions`). If it does not find more on the full set, remove it again.
- Questions such as "Wat betekent deze wet precies?" fit almost any article, so they can also push the right one down. The model wrote a few of those for a small law.
- With 17 questions, a difference of one is not significant; hybrid search loses four. The result may be different for questions that name an article number or an exact term. The eval set has none yet.
- These were throwaway experiments directly on the database, so there is no command in the repository to repeat them. A larger model may rewrite better than the small one that we tried.

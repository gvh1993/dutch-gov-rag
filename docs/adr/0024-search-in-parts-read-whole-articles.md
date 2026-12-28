# 24. Search in parts, give the model the whole article

- **Status:** Accepted
- **Date:** 2026-12-28

## Context

An article of more than 2,000 characters is stored in parts ([ADR 2](0002-one-citation-per-chunk.md)). Search finds one of those parts, and the model only got that one. For "Wanneer mag een Woo-verzoek geweigerd worden?" (when may a Woo request be refused?) that was the second part of article 5.1, while the most important grounds for refusal are in the first part. The answer was wrong or "I do not know".

A half article is a risk for every question: the model cannot see that something is missing, and the answer has a valid citation.

## Decision

- Search stays as it is: it compares the question with the parts.
- Before the model answers, every part that search found is replaced by the whole article or section that it belongs to. An article that is found twice is given once, in the place of its best part. So every article is one source with one number.
- All sources together have a maximum length. When a whole article does not fit, the model gets only the parts that search found, as before.
- The parts are read with the same filter on access as every search ([ADR 10](0010-access-per-document-in-the-query.md)).

This is known as small-to-big or parent document retrieval: small texts are easier to find, and big ones are easier to understand.

## What was measured

RESULT_PLACEHOLDER

## Why not something else?

- **Split the articles in another way.** Measured with the same questions as in [ADR 23](0023-questions-in-plain-language-for-search.md), with its written questions turned on. The other two find no more, and article 5.1 drops out of the first ten:

  | Stored as | Evals (17), first 10 | Other questions (38), first 10 | Place of article 5.1 |
  | --- | --- | --- | --- |
  | **Parts of at most 2,000 characters** | 17 | 35 | 10 |
  | Whole articles | 16 | 35 | 14 |
  | One part per numbered paragraph | 16 | 35 | 16 |

  The written questions were not made again for the other two, so their scores can be a little too low.
- **Put the results in a better order with a second model** (reranking). A small model for this, bge-reranker-v2-m3, found one of the 17 more in the first five, none more of the other 38, and needs a server of its own. Letting Gemma 4 (31B) choose from twenty texts put all 17 in the first five, but every question then waits for an extra call. The model already gets ten texts, and all 17 are in those.
- **A table with whole articles.** The database already knows which parts belong together: they have the same citation and the same link.

## Consequences

- Few articles are affected: 8 of the 602 in the Woo and the Awb are stored in parts. In the test, the text for the model became 3% longer for the median question.
- Every source costs one small query on the database.
- A very long article can still be given in part, and the model does not know that.
- An AI application that uses the MCP server still finds parts. It can read the whole article with its citation ([ADR 13](0013-an-mcp-server-that-only-searches-and-reads.md)).

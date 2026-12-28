# 24. Search in parts, give the model the whole article

- **Status:** Accepted
- **Date:** 2026-12-28

## Context

An article of more than 2,000 characters is stored in parts ([ADR 2](0002-one-citation-per-chunk.md)). Search finds one of those parts, and the model only got that one. For "Wanneer mag een Woo-verzoek geweigerd worden?" (when may a Woo request be refused?) that was the second part of article 5.1, while the most important grounds for refusal are in the first part. The answer was wrong or "I do not know".

A half article is a risk for every question: the model cannot see that something is missing, and the answer has a valid citation.

## Decision

- Search stays as it is: it compares the question with the parts.
- An import stores the text of the whole article or section with every part of it, when that is at most 7,000 bytes. The longest article of the Woo and the Awb has about 6,000. Of a longer one, the model gets only the parts that were found.
- The model gets that whole text for every part that search found. An article that is found twice is given once, in the place of its best part. So every article is one source with one number.
- All sources together have a maximum length. The parts that search found come first, and the space that is left is used to make articles whole. So a very long article never takes the place of another result; the model then gets only the parts that were found, as before.
- The check for hidden instructions also reads that whole text, and not only the parts ([ADR 21](0021-a-check-for-hidden-instructions.md)). Otherwise an instruction could hide in the place where a section is split.

This is known as small-to-big or parent document retrieval: small texts are easier to find, and big ones are easier to understand.

## What was measured

The 20 questions of the evals with `gemma4:31b`, on the same database with the same written questions ([ADR 23](0023-questions-in-plain-language-for-search.md)):

| | Correct | Partly | Wrong | Time per answer |
| --- | --- | --- | --- | --- |
| Written questions on, parts (before) | 16 | 3 | 1 | 2.6 s |
| **Written questions on, whole articles** | **17** | **2** | **1** | 2.3 s |
| Written questions off, parts (before) | 16 | 1 | 3 | 1.7 s |
| Written questions off, whole articles | 16 | 1 | 3 | 2.7 s |

One question changed: the one about refusing a request is correct now. With the written questions off nothing changes, because search does not find article 5.1 then. The times were measured while other programs used the computer, so the differences between them say little.

In a test outside the application, the text for the model changed for 13 of 55 questions. Claude read those answers: one became much better, two left out a detail, and the others stayed about the same.

## Why not something else?

- **Split the articles in another way.** Measured with the same questions as in [ADR 23](0023-questions-in-plain-language-for-search.md), with its written questions turned on. The other two find no more, and article 5.1 drops out of the first ten:

  | Stored as | Evals (17), first 10 | Other questions (38), first 10 | Place of article 5.1 |
  | --- | --- | --- | --- |
  | **Parts of at most 2,000 characters** | 17 | 35 | 10 |
  | Whole articles | 16 | 35 | 14 |
  | One part per numbered paragraph | 16 | 35 | 16 |

  The written questions were not made again for the other two, so their scores can be a little too low.
- **Put the results in a better order with a second model** (reranking). A small model for this, bge-reranker-v2-m3, found one of the 17 more in the first five, none more of the other 38, and needs a server of its own. Letting Gemma 4 (31B) choose from twenty texts put all 17 in the first five, but every question then waits for an extra call. The model already gets ten texts, and all 17 are in those.
- **Put the parts together when someone asks a question.** That needs no extra column, but the database does not know for sure which parts belong together: two sections of one document can have the same heading.
- **A separate table with whole articles.** Neater, but one more table and a join, to save a few kilobytes: for almost every article the text is short.

## Consequences

- Few articles are affected: 8 of the 602 in the Woo and the Awb are stored in parts. In the test, the text for the model became 3% longer for the median question.
- The text of a short article is stored twice, and that of a long one with every part.
- After the update, the API imports every law again when it starts, because only an import knows which parts belong together. The written questions stay. Without internet, or with the refresh turned off, the model gets parts until someone imports the law. The same holds for internal documents.
- A very long article can still be given in part, and the model does not know that. In a section of more than 7,000 bytes, an instruction can still hide in the place where it is split, as before.
- An AI application that uses the MCP server still finds parts. It can read the whole article with its citation ([ADR 13](0013-an-mcp-server-that-only-searches-and-reads.md)).

# Six questions about the design

These are the choices that shape this application the most. Each question comes with the places where the reasons, the numbers and the code are.

A complete answer has four parts: the problem, the choice, the alternative, and the downside of the choice.

## 1. Why RAG, and not a model trained on the laws?

- [Glossary](glossary.md): what RAG is
- [ADR 16](adr/0016-laws-refreshed-by-fingerprint.md): what happens when a law changes
- [How it works](how-it-works.md#answer-a-question): the steps from question to answer

## 2. Why one PostgreSQL database, and not a separate vector database? When would a separate one be better?

- [ADR 1](adr/0001-pgvector-as-the-first-vector-store.md): the choice for pgvector
- [ADR 3](adr/0003-local-embeddings-with-bge-m3.md): why search compares the question with every chunk
- [ADR 10](adr/0010-access-per-document-in-the-query.md): why the access rights are part of the search query

## 3. Why no hybrid search?

- [Pull request 12](https://github.com/gvh1993/dutch-gov-rag/pull/12): the comparison with the current search, and the draft of ADR 7
- [Search report](evals/retrieval.md): which questions the current search misses

## 4. Why does code check the citations, and not the model?

- [ADR 4](adr/0004-only-answers-with-valid-citations.md): the check, and what it does not prove
- [`AnswerParser`](../src/DutchGovRag.Application/Features/Answers/AnswerParser.cs): the check in code
- [Limitations](limitations.md): an example of a convincing answer that is incomplete

## 5. Why does the model read the mail, but does code calculate the deadline and does a person decide?

- [ADR 15](adr/0015-only-words-of-the-mail-in-a-proposal.md): what the model may do, and what code checks
- [ADR 17](adr/0017-an-employee-decides-on-every-request.md): the deadline and the decision
- [`DecisionDeadline`](../src/DutchGovRag.Domain/WooRequests/DecisionDeadline.cs): the calculation in code
- [Mail report](evals/mail.md): how often the small model reads a mail completely right

## 6. Why a local model, and what is the price of that choice?

- [ADR 3](adr/0003-local-embeddings-with-bge-m3.md) and [ADR 4](adr/0004-only-answers-with-valid-citations.md): the choice of the two models
- [Evals](evals/README.md): the scores of the small default model
- [Limitations](limitations.md): speed and quality

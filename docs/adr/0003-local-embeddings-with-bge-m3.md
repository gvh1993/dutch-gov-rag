# 3. Local embeddings with bge-m3, exact search

- **Status:** Accepted
- **Date:** 2026-12-22

## Context

Search compares the meaning of a question with the meaning of each chunk, so both need an embedding from the same model. The texts are Dutch. Development should be free.

## Decision

- Use bge-m3 through Ollama. It is multilingual, has an MIT license, accepts texts far longer than our chunks (8,192 tokens), and needs no special prefix for questions or documents.
- The use cases depend on `IEmbeddingGenerator` from Microsoft.Extensions.AI, so another provider, such as Azure OpenAI, only changes the registration in `Infrastructure`.
- Search is exact: PostgreSQL compares the question with every chunk. An approximate index (HNSW) is faster for large tables but can miss results, and a few laws give only thousands of chunks.
- The API creates its table itself, in Development only. There is one table and its content can always be imported again, so a migration tool adds nothing yet. Since [ADR 14](0014-entity-framework-core-for-storage.md) there are migrations.
- Importing is only available in Development, because the API has no authentication.

## Consequences

- Importing a large law takes minutes on a CPU: about 34 seconds for the 55 chunks of the Wet open overheid on 4 cores.
- The length of the vectors is part of the table. Another model means a migration and importing again.
- We chose the model on its properties. A first try with the Awb and the Wet open overheid (606 chunks) puts the right article in the first five results for most questions, but not for "Wanneer mag een Woo-verzoek geweigerd worden?": the grounds for refusal (Artikel 5.1) are not in the first 20 results. The law itself never uses the abbreviation "Woo". The [evals](../evals/README.md) should measure this, and tell whether keyword search next to vector search (hybrid search) helps. See [ADR 5](0005-evals-through-the-public-api.md) for the first results, and [ADR 7](0007-no-hybrid-search.md) for why there is no hybrid search.
- The AppHost checks the model online at every start, so starting it needs an internet connection.
- Before the first deployment we need a way to create the schema and import laws outside Development.

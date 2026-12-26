# 14. Entity Framework Core for storage

- **Status:** Accepted
- **Date:** 2026-12-24

## Context

The storage used Npgsql with SQL written by hand, for two tables and a few queries. That had two weaknesses. A change of the schema that a query did not follow only failed when the query ran, not when the code was built. And every change of the schema had to be written by hand, in a way that also works for an existing database.

The next steps of the [roadmap](../../README.md#roadmap) make this heavier: a schema outside Development in step 4, and ordinary business data such as mails and approvals in step 5.

## Decision

- Entity Framework Core stores and searches the chunks, with `Npgsql.EntityFrameworkCore.PostgreSQL` and `Pgvector.EntityFrameworkCore`. It stays in `Infrastructure`, behind the same ports as before. The architecture tests check that no other layer uses it.
- Queries are LINQ, so the compiler checks the names. This includes the search on vectors: `CosineDistance` becomes the operator `<=>` of pgvector.
- Every query starts with the same method, `ReadableBy`, which only returns chunks that the reader may see ([ADR 10](0010-access-per-document-in-the-query.md)). It becomes part of the SQL, so the database still filters before it ranks.
- The schema is changed with migrations. The API runs them when it starts, in Development only for now. Instances that start together wait for each other. A test fails when the model has changed and the migration is missing.
- A database from before this decision already has the tables. The first migration is then recorded as done, and the data stays.

## Why not something else?

- **SQL by hand** shows exactly what the database does, and it was fine for one search query. It does not get checked when the code is built.
- **Entity Framework Core for the schema, SQL for the search** was the plan when we were not sure that the package for vectors works with this version. It does, so there is no reason to have two ways.
- **Dapper** saves some code that reads rows, but has the same weaknesses as SQL by hand.

## Consequences

- The SQL is generated. To see it, set the log level of `Microsoft.EntityFrameworkCore.Database.Command` to `Information`; the values are left out. The integration tests run every query against a real PostgreSQL.
- `Pgvector.EntityFrameworkCore` 0.3.0 was built against version 9 of the PostgreSQL provider, and we use version 11. The tests cover what we use, but an update of either can break it.
- Entity Framework Core has no "insert or update" for PostgreSQL. When two imports add the same new document at the same moment, the second one fails and is tried once more.
- An import sends one insert per chunk, in batches. That is slower than a bulk copy, but the embeddings take far more time.
- The library for PostgreSQL reads the types of the database once, at the first connection. A chat page that connects before the API has made the schema does not know the type for vectors, and has to be restarted. The AppHost starts the API first, so it does not happen there. Step 4 has to keep that order.
- Two small pieces of SQL are left: the health check, which asks PostgreSQL whether pgvector is available, and the step that takes over tables from before the migrations. The second can be removed later.
- A database with the table `law_chunks`, from before the internal documents, is no longer converted. The old table stays, but its laws have to be imported again.

# 14. SQL for the search now, Entity Framework Core from step 4

- **Status:** Accepted
- **Date:** 2026-12-24

## Context

The storage uses Npgsql with SQL written by hand. Entity Framework Core is the usual choice in .NET, so a reader will ask why it is not here. Until now that was not written down.

There are two tables, `documents` and `chunks`. An import replaces all chunks of a document in one transaction, and a search ranks chunks by the distance between vectors. The next steps of the [roadmap](../../README.md#roadmap) change this: step 4 needs a schema that can be updated outside Development, and step 5 adds ordinary business data, such as mails, extracted fields, approvals and an audit trail.

## Decision

- Until step 4 the SQL stays, in one class behind the ports in `Application`. Every value is a parameter, never a part of the text of the query.
- Step 4 introduces Entity Framework Core, for the schema with migrations and for the data that step 5 adds. It stays in `Infrastructure`: `Domain` and `Application` do not refer to it, and the architecture tests already check that.
- The first migration must also work for a database that was made with the current SQL.
- The search query can become LINQ or stay SQL inside Entity Framework Core. That is decided then, with one condition: the filter on groups stays in the query, before the ranking ([ADR 10](0010-access-per-document-in-the-query.md)).

## Why not something else?

- **Entity Framework Core now** gives migrations and column names that the compiler checks. But there are no entities with changes to track yet, and the query that matters most depends on operators of PostgreSQL and pgvector. In SQL it is easy to see that the filter on groups comes first.
- **SQL for everything, also later** means writing every change of the schema by hand. That already happened once, for the table from before the internal documents, and it does not scale.
- **Dapper** saves some code that reads rows, but does not help with the schema.

## Consequences

- Until step 4, a typing error in a column name only shows up in the integration tests. They run against a real PostgreSQL.
- Changes to the schema are written by hand until then, so we avoid them.
- The package for vectors in Entity Framework Core, `Pgvector.EntityFrameworkCore` 0.3.0, was built against version 9 of the PostgreSQL provider. Whether it works with version 11 has to be tried first. If not, the search query stays SQL.
- For a while there may be two ways to reach the database: Entity Framework Core for ordinary data, and SQL for the search.

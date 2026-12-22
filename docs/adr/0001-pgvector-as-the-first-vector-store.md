# 1. PostgreSQL with pgvector as the first vector store

- **Status:** Accepted
- **Date:** 2026-12-22

## Context

The assistant needs a store for text chunks and their embeddings. The original design names Azure AI Search. Its free tier offers 50 MB of storage and the next tier up has a fixed monthly price, while the project should cost nothing during development.

## Decision

- Start with PostgreSQL and the pgvector extension, running locally in a container.
- The search port will be an interface in `Application`, implemented in `Infrastructure`. No other layer refers to Npgsql or pgvector types; the architecture tests enforce this for `Domain` and `Application`.
- The interface is added together with its first use case, not before: its shape should follow from a real query.

## Consequences

- Development and CI are free, and the integration tests run against the same database image as local development.
- An Azure AI Search adapter can be added later without changing the use cases.
- Features that Azure AI Search has built in, such as semantic ranking, would have to be built or left out.

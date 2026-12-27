# 22. Clean Architecture with feature folders

- **Status:** Accepted
- **Date:** 2026-12-27

## Context

The solution has had the layers of Clean Architecture since the first pull request, but the reason was never written down. This ADR was written afterwards. It compares the layers with the obvious alternative, vertical slices, for the application as it is now: 13 use cases, two hosts, and one PostgreSQL database.

In a vertical slice, everything for one use case is together: the endpoint, the logic and the query. In Clean Architecture, the code is split by its role, and dependencies point inwards.

## Decision

- We keep the layers as projects: `Domain`, `Application`, `Infrastructure`, and the hosts `Api` and `Web`. `LayerDependencyTests` checks the direction of the dependencies.
- Inside `Application` and the hosts, code is grouped per feature, as in vertical slices. So the layers do not hide what the application does.
- A port is added to `Application` together with its first use case, not before. There are five now.

The reasons:

- **Two hosts and an MCP server use the same use cases.** The chat page and the API both use `AnswerQuestionHandler`. The search endpoint and the MCP tool both use `SearchLawsHandler`. The logic has to be separate from the endpoint anyway.
- **The features share rules that must not differ.** Answering uses search, and search uses the chunks of the import. What a user may read is decided in one place, `ReadableBy` ([ADR 10](0010-access-per-document-in-the-query.md)).
- **There are real domain rules**, such as the deadline and the review of a Woo request ([ADR 17](0017-an-employee-decides-on-every-request.md)). In their own project, they cannot depend on the database or on a model.

## Why not something else?

- **Vertical slices in one project** need fewer files and no ports for simple queries, and a change stays in one folder. A rich domain model is possible there too. It is the better choice for an application with one host and mostly simple reading and writing. Here, the slices would soon need shared code for search, access and the Woo request, and we would have to guard the boundaries of that code ourselves.
- **Clean Architecture without feature folders**, with folders such as `Handlers` and `Interfaces`, spreads one feature even more, and has no advantage here.

## Consequences

- One feature touches several projects. The refresh of laws ([ADR 16](0016-laws-refreshed-by-fingerprint.md)) changed 25 files in `Api`, `Application` and `Infrastructure`.
- Some use cases add almost nothing: `ListWooRequestsHandler` and `ReadSourceHandler` only pass the call on to a port. We accept that, so every host works in the same way.
- To follow a request to its query, a reader goes through a port to another project.
- The features are not fully separate. `Answers` and `Search` use types of `Import`, for example. Only the separation between reading mail and answering questions is tested.
- Look at this choice again when one host is left, or when most new use cases only pass a call on.

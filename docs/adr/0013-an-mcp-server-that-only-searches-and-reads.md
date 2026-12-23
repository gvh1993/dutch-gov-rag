# 13. An MCP server that only searches and reads

- **Status:** Accepted
- **Date:** 2026-12-23

## Context

People already work in AI applications, such as Claude Code and GitHub Copilot. Those can use other systems through the Model Context Protocol (MCP): the system offers tools with a description, and the language model of the AI application decides when to call one. So a developer or lawyer can ask a question where they already work, and get the sources of this assistant.

That is a different situation from the chat page. The answer is written by a model that we do not choose, and that model often has other tools too, such as a terminal or a mailbox. Texts from our sources end up next to those.

## Decision

- Two tools. `search_sources` finds the texts closest to a question. `read_source` gets one whole article or section by its citation, because search can return only a part of it. Both return the text with its citation and link. Nothing can be changed or imported.
- The tools return sources, not our answer. The AI application has a model of its own, usually a larger one.
- The endpoint is `/mcp` in the API, made with the official C# SDK. The API already checks tokens and counts requests per user. The tools call the handlers of the application layer directly, just like the endpoints and the chat page.
- Access is per user ([ADR 10](0010-access-per-document-in-the-query.md)). The user logs in at the login server, and the AI application gets a token with the groups of that user. The model cannot pass a user or group: they are not arguments of a tool. `read_source` gives the same reply for a source that does not exist and one that the user may not read.
- A request without a token is refused with the address of the login server, as MCP prescribes (RFC 9728). The document with that address is public.
- AI applications share one client in Keycloak, `ai-tools`. It has no secret, because it runs on the user's machine, so it needs PKCE and only accepts two local addresses. Keycloak asks the user for consent the first time. Without that, any program on that machine could get a token unnoticed when the browser is still logged in. Its tokens have no roles: an AI application can never import, also not when its user can.
- The server keeps no session, which is the default of the current version of MCP. Any instance can handle any request.

## Why not something else?

- **A tool that returns the answer of the assistant** would keep the citation check ([ADR 4](0004-only-answers-with-valid-citations.md)). But then a small model reads the sources, and a larger one summarises its summary. It also takes up to a minute without a GPU.
- **A separate host** for MCP, like the chat page has, would need the same tokens, limits and settings as the API. The chat page is separate because it logs in with cookies. That reason does not exist here.
- **A local program (stdio)** that the AI application starts is the simplest form of MCP. But it needs the password of the database on every machine, and then the access per document is no longer enforced.
- **Registration of unknown clients** (client ID metadata documents) needs no client id in the settings of the AI application. In Keycloak it is a feature that has to be turned on, and Keycloak then has to reach the internet. It can be added later.
- **The HTTP API with an OpenAPI description** also works for some AI applications, but not for most of them, and without a standard way to log in.

## Consequences

- **Texts can leave the organisation.** With an AI application that uses a model in the cloud, the question and the texts that it finds go to that provider. For laws that does not matter; for internal documents it does. We cannot see which model is used. To offer only laws, remove the `groups` mapper from the client `ai-tools`.
- **There is no citation check on the answer.** The server asks the model to name its sources, but cannot enforce it.
- **Prompt injection can do more damage here.** An instruction in a document reaches a model that may have other tools. The server says that texts are data, which is advice and not protection. The set of attacks ([ADR 12](0012-prompt-injection-measured-with-bait.md)) does not measure this. The AI application must ask its user before it does something that cannot be undone.
- The tokens are for the whole API (`dutch-gov-rag-api`), not only for `/mcp`. So an AI application can also ask for answers, with the rights and limits of the same user. Tokens for one address need a feature of Keycloak that is still experimental.
- Clients can ask for an offline token, so the user does not have to log in every day. A blocked account or a changed group still takes effect within five minutes, the lifetime of an access token.
- After the first consent, Keycloak does not ask again until the user or an administrator withdraws it. So another program that uses the same client is only stopped before that. Client ID metadata documents do not solve this either: on one machine, programs can pretend to be each other.
- A citation is not always unique: two internal documents can have the same title. `read_source` then returns both, each with its own link. Two sections with the same heading in one document come back as one text.
- Another AI application needs its own local address in the realm file.
- Tool arguments are questions, so they stay out of the telemetry ([ADR 8](0008-telemetry-without-questions.md)). The tracing of the SDK is not turned on, so a trace shows a request to `/mcp` and not which tool was called.
